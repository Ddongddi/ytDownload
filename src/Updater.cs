using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Updater
{
    private const string Repository = "Ddongddi/ytDownload";
    private const string Installer = "ytDownload-Setup.exe";
    private const string PublicKey = "<RSAKeyValue><Modulus>2rlAAu8P1qBZLjLBcJiBZATPl4FX3jrPT5xhrtdwJ5Dl2bJ9RwTGRZf3YRJROK7TqUSAPUX4pM1MvZ/WGqDVBvdRWWVEC7NvWzrUHhOuqoA8f4GNLaqCUHHWfOBc92eoJtWhXT59SV8jhwPKuemAR6tUcsKZzE0+H8PO8NSpNQ/7IClIPVH2K3rd/tCyLR21ogrcXqPoM7Ujl371XuyNB5LwY3U6Vi9hrMfvzBZAQHT+Tdyb1iUKOg52qXeZ6tujiCC4ikiHJgUtFUoFPHcXCukY/zAyh8Q/rTp0gNtjxMO6m5Oz77R0xqq5rJeoyIeJLw22rjdWnZ7arpi2tts6P1C2EknhA1otxS/RCwVyokQNZCI9mv4AQ8UZOqg3+DiWqAsgLZ972Q12MpAP/xTVuWWXKTgqCCSggJneqmnGL0dAeiisFXkQniWzbzQu/OlPiRmMYS2y/ngxTobJtTU4lBSk4r1BJytseyiODIhZf8ZeuEd1RuuZYVUQjQxjMHIV</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    private static readonly string UpdateFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ytDownload", "updates");

    internal static readonly Version Current = new Version(
        Assembly.GetExecutingAssembly().GetName().Version.ToString(3));

    internal static bool Installed()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ytDownload_is1"))
        {
            var location = key == null ? null : key.GetValue("InstallLocation") as string;
            return location != null && string.Equals(location.TrimEnd('\\'), Application.StartupPath.TrimEnd('\\'),
                StringComparison.OrdinalIgnoreCase);
        }
    }

    private static HttpClient Client()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var client = new HttpClient(new HttpClientHandler { UseCookies = false });
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ytDownload/" + Current);
        client.Timeout = TimeSpan.FromSeconds(30);
        client.MaxResponseContentBufferSize = 32 * 1024 * 1024;
        return client;
    }

    internal static async Task<Version> Check()
    {
        using (var client = Client())
        {
            var json = await client.GetStringAsync("https://api.github.com/repos/" + Repository + "/releases/latest");
            var release = new JavaScriptSerializer().Deserialize<Release>(json);
            Version version;
            if (release == null || release.draft || release.prerelease || release.tag_name == null ||
                !Regex.IsMatch(release.tag_name, @"\Av[0-9]+\.[0-9]+\.[0-9]+\z") ||
                !Version.TryParse(release.tag_name.Substring(1), out version) || version <= Current)
                return null;
            return version;
        }
    }

    private sealed class Release
    {
        public string tag_name { get; set; }
        public bool draft { get; set; }
        public bool prerelease { get; set; }
    }

    internal static async Task<string> Download(Version version)
    {
        string tag = "v" + version.ToString(3);
        string url = "https://github.com/" + Repository + "/releases/download/" + tag + "/" + Installer;
        using (var client = Client())
        {
            byte[] signature = await client.GetByteArrayAsync(url + ".sig");
            byte[] bytes = await client.GetByteArrayAsync(url);
            Verify(tag, bytes, signature);
            Directory.CreateDirectory(UpdateFolder);
            string path = Path.Combine(UpdateFolder, "ytDownload-" + Guid.NewGuid().ToString("N") + ".exe");
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stream.Write(bytes, 0, bytes.Length);
            return path;
        }
    }

    internal static void Verify(string tag, byte[] bytes, byte[] signature)
    {
        using (var sha = SHA256.Create())
        using (var rsa = new RSACryptoServiceProvider())
        {
            rsa.PersistKeyInCsp = false;
            rsa.FromXmlString(PublicKey);
            string hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            var data = Encoding.ASCII.GetBytes(tag + "\n" + hash);
            if (!rsa.VerifyData(data, "SHA256", signature))
                throw new InvalidDataException("업데이트 서명을 확인할 수 없습니다.");
        }
    }

    internal static void Install(string file)
    {
        string args = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /UPDATE=1 /DIR=" +
            ChildProcess.Quote(Application.StartupPath);
        using (var process = Process.Start(new ProcessStartInfo(file, args) {
            UseShellExecute = false, WorkingDirectory = UpdateFolder
        })) { }
    }

    internal static async Task CleanUp()
    {
        if (!Directory.Exists(UpdateFolder)) return;
        foreach (string file in Directory.GetFiles(UpdateFolder, "ytDownload-*.exe"))
        {
            if (!Regex.IsMatch(Path.GetFileName(file), @"\AytDownload-[a-f0-9]{32}\.exe\z")) continue;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { File.Delete(file); break; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { break; }
                await Task.Delay(500);
            }
        }
    }
}
