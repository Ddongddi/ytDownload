using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class Settings
{
    private static readonly string Location = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ytDownload", "settings.json");
    public string Folder { get; set; }
    public int Format { get; set; }
    public Dictionary<string, string> Paths { get; set; }
    public bool? TelemetryConsent { get; set; }
    public string InstallId { get; set; }
    public string TelemetryEndpoint { get; set; }

    public Settings()
    {
        Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        Paths = new Dictionary<string, string>();
        InstallId = Guid.NewGuid().ToString("N");
    }

    public static Settings Load()
    {
        try
        {
            var settings = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(Location));
            if (settings != null && settings.Paths != null && !string.IsNullOrWhiteSpace(settings.Folder))
            {
                if (string.IsNullOrWhiteSpace(settings.InstallId))
                    settings.InstallId = Guid.NewGuid().ToString("N");
                return settings;
            }
        }
        catch (Exception) { }
        return new Settings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Location));
        string temporary = Location + ".tmp";
        File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(this));
        if (File.Exists(Location)) File.Replace(temporary, Location, null);
        else File.Move(temporary, Location);
    }
}

internal sealed class Tools
{
    public const string Downloader = "yt-dlp.exe";
    public const string Ffmpeg = "ffmpeg.exe";
    public const string Deno = "deno.exe";
    public static readonly string[] Required = { Downloader, Ffmpeg, Deno };
    private static readonly string[] Packages = { "yt-dlp.yt-dlp", "yt-dlp.FFmpeg", "DenoLand.Deno" };
    private readonly Settings settings;
    private readonly string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public readonly Dictionary<string, string> Paths = new Dictionary<string, string>();

    public Tools(Settings settings) { this.settings = settings; }

    public string[] Missing()
    {
        return Required.Where(key => !Paths.ContainsKey(key)).ToArray();
    }

    private static bool Valid(string file, string key)
    {
        return !string.IsNullOrEmpty(file) && Path.IsPathRooted(file)
            && Path.GetFileName(file).Equals(key, StringComparison.OrdinalIgnoreCase)
            && File.Exists(file) && (key != Ffmpeg || File.Exists(Path.Combine(Path.GetDirectoryName(file), "ffprobe.exe")));
    }

    private IEnumerable<string> Candidates(string key)
    {
        string file;
        if (settings.Paths.TryGetValue(key, out file)) yield return file;
        var paths = new[] {
            Environment.GetEnvironmentVariable("Path"),
            Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User),
            Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine)
        };
        foreach (string path in string.Join(";", paths).Split(';'))
        {
            string dir = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            if (Path.IsPathRooted(dir)) yield return Path.Combine(dir, key);
        }
        string root = Path.Combine(local, @"Microsoft\WinGet\Packages");
        if (!Directory.Exists(root)) yield break;
        string package = Packages[Array.IndexOf(Required, key)];
        foreach (string dir in Directory.GetDirectories(root, package + "_*"))
            foreach (string candidate in Directory.GetFiles(dir, key, SearchOption.AllDirectories))
                yield return candidate;
    }

    public void Refresh()
    {
        Paths.Clear();
        foreach (string key in Required)
        {
            string file = Candidates(key).FirstOrDefault(candidate => Valid(candidate, key));
            if (file != null) Paths[key] = file;
        }
    }

    public bool Select(string key, string file)
    {
        if (!Valid(file, key)) return false;
        settings.Paths[key] = file;
        Paths[key] = file;
        return true;
    }

    public bool HasWinGet
    {
        get { return File.Exists(Path.Combine(local, @"Microsoft\WindowsApps\winget.exe")); }
    }

    public async Task Install(string key)
    {
        string package = Packages[Array.IndexOf(Required, key)];
        var info = new ProcessStartInfo(Path.Combine(local, @"Microsoft\WindowsApps\winget.exe"),
            "install --id " + package + " --exact --source winget --scope user --silent " +
            "--accept-package-agreements --accept-source-agreements --disable-interactivity");
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        using (var process = Process.Start(info))
        {
            await Task.Run(() => process.WaitForExit());
            Refresh();
            if (!Paths.ContainsKey(key))
                throw new InvalidOperationException(package + " 설치 실패 (" + process.ExitCode + ")");
        }
    }
}
