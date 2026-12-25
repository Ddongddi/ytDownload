using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class Telemetry
{
    public const string DefaultEndpoint = "https://ytdl.ddongddi.cloud/api/v1/errors";
    public static string AppVersion { get { return Updater.Current.ToString(3); } }

    private static readonly Regex UrlRegex = new Regex(@"https?://\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex WinUserRegex = new Regex(@"([A-Za-z]:\\Users\\)[^\\/\r\n]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex WinPathRegex = new Regex(@"[A-Za-z]:\\[^\r\n""'<>|]+", RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new Regex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);
    private static readonly Regex YtIdRegex = new Regex(@"\[[A-Za-z0-9_-]{11}\]", RegexOptions.Compiled);

    public static string Sanitize(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        string value = text.Trim();
        value = UrlRegex.Replace(value, "<URL>");
        value = WinPathRegex.Replace(value, "<PATH>");
        value = WinUserRegex.Replace(value, "$1<USER>");
        value = EmailRegex.Replace(value, "<EMAIL>");
        value = YtIdRegex.Replace(value, "[<ID>]");
        if (value.Length > 1000) value = value.Substring(0, 1000);
        return value;
    }

    public static void ReportError(Settings settings, Tools tools, string stage, string errorType, string message,
        int formatIndex, bool playlist)
    {
        if (settings == null || settings.TelemetryConsent != true) return;
        string endpoint = string.IsNullOrWhiteSpace(settings.TelemetryEndpoint) ? DefaultEndpoint : settings.TelemetryEndpoint.Trim();
        string installId = string.IsNullOrWhiteSpace(settings.InstallId) ? "anonymous" : settings.InstallId;
        string[] missing = tools != null ? tools.Missing() : new string[0];
        var payload = new Dictionary<string, object>
        {
            { "app_version", AppVersion },
            { "install_id", installId },
            { "os_version", Environment.OSVersion.VersionString },
            { "stage", stage ?? "unknown" },
            { "error_type", errorType ?? "error" },
            { "error_message", Sanitize(message) },
            { "format_index", formatIndex },
            { "playlist", playlist },
            { "missing_tools", missing }
        };
        string json = new JavaScriptSerializer().Serialize(payload);
        Task.Run(() => Send(endpoint, json));
    }

    public static void ReportCrash(Exception ex)
    {
        if (ex == null) return;
        try
        {
            var settings = Settings.Load();
            if (settings.TelemetryConsent != true) return;
            string endpoint = string.IsNullOrWhiteSpace(settings.TelemetryEndpoint) ? DefaultEndpoint : settings.TelemetryEndpoint.Trim();
            var payload = new Dictionary<string, object>
            {
                { "app_version", AppVersion },
                { "install_id", string.IsNullOrWhiteSpace(settings.InstallId) ? "anonymous" : settings.InstallId },
                { "os_version", Environment.OSVersion.VersionString },
                { "stage", "crash" },
                { "error_type", ex.GetType().Name },
                { "error_message", Sanitize(ex.Message + "\n" + ex.StackTrace) },
                { "format_index", settings.Format },
                { "playlist", false },
                { "missing_tools", new string[0] }
            };
            Send(endpoint, new JavaScriptSerializer().Serialize(payload));
        }
        catch (Exception) { }
    }

    internal static bool Send(string endpoint, string json)
    {
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(endpoint);
            request.Method = "POST";
            request.ContentType = "application/json; charset=utf-8";
            request.UserAgent = "ytDownload/" + AppVersion;
            request.Timeout = 5000;
            request.ReadWriteTimeout = 5000;
            byte[] data = Encoding.UTF8.GetBytes(json);
            request.ContentLength = data.Length;
            using (var stream = request.GetRequestStream())
                stream.Write(data, 0, data.Length);
            using (var response = (HttpWebResponse)request.GetResponse())
                return (int)response.StatusCode >= 200 && (int)response.StatusCode < 300;
        }
        catch (Exception) { return false; }
    }
}

internal sealed class ConsentDialog : Form
{
    private readonly Font titleFont = new Font("Malgun Gothic", 12F, FontStyle.Bold);
    private readonly Font sectionFont = new Font("Malgun Gothic", 9F, FontStyle.Bold);
    private readonly Font bodyFont = new Font("Malgun Gothic", 8.75F, FontStyle.Regular);
    private readonly Font smallFont = new Font("Malgun Gothic", 8.25F, FontStyle.Regular);

    public bool ConsentGranted { get; private set; }

    public ConsentDialog(bool? currentConsent)
    {
        Text = "오류 정보 익명 수집 안내";
        Font = bodyFont;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(496, 408);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        Icon = Theme.CreateAppIcon();
        HandleCreated += delegate { Theme.ApplyWindowChrome(this); };

        var badge = new Panel { BackColor = Theme.Canvas };
        badge.SetBounds(22, 18, 34, 34);
        badge.Paint += delegate(object s, PaintEventArgs e)
        {
            Theme.DrawBrandBadge(e.Graphics, new Rectangle(0, 0, badge.Width - 1, badge.Height - 1));
        };
        Controls.Add(badge);

        Controls.Add(new Label
        {
            Text = "오류 발생 시 익명 정보 수집 안내",
            Font = titleFont,
            ForeColor = Theme.Ink,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(66, 15)
        });

        string subText = currentConsent == null
            ? "더 안정적인 다운로드를 위해 오류 발생 시에만 익명 진단을 전송할 수 있습니다."
            : (currentConsent == true ? "현재 설정: 익명 오류 정보 수집에 동의함" : "현재 설정: 익명 오류 정보 수집 안 함");
        var sub = new Label
        {
            Text = subText,
            Font = smallFont,
            ForeColor = currentConsent == true ? Theme.SuccessFg : Theme.InkSecondary,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(67, 41)
        };
        Controls.Add(sub);
        sub.BringToFront();

        // Card 1: What is collected
        var collectCard = new CardPanel();
        collectCard.SetBounds(22, 70, 452, 118);
        Controls.Add(collectCard);

        collectCard.Controls.Add(new Label
        {
            Text = "수집하는 정보 (오류 발생 시에만 전송)",
            Font = sectionFont,
            ForeColor = Theme.Accent,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(16, 14)
        });
        collectCard.Controls.Add(new Label
        {
            Text = "•  익명화된 오류 유형 및 메시지 (URL·경로 자동 제거)\r\n" +
                   "•  앱 버전, Windows 버전, 선택한 다운로드 형식\r\n" +
                   "•  필수 도구(yt-dlp, ffmpeg, deno) 설치 여부 및 임의 익명 ID",
            Font = bodyFont,
            ForeColor = Theme.Ink,
            BackColor = Theme.Surface,
            Location = new Point(16, 40),
            Size = new Size(420, 66)
        });

        // Card 2: What is NOT collected
        var excludeCard = new CardPanel();
        excludeCard.SetBounds(22, 198, 452, 98);
        Controls.Add(excludeCard);

        excludeCard.Controls.Add(new Label
        {
            Text = "수집하지 않는 정보",
            Font = sectionFont,
            ForeColor = Theme.InkSecondary,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(16, 14)
        });
        excludeCard.Controls.Add(new Label
        {
            Text = "•  YouTube 링크(URL), 영상 제목, 파일명 및 저장 폴더 경로\r\n" +
                   "•  Windows 사용자명, IP 주소 등 개인을 식별할 수 있는 모든 정보",
            Font = bodyFont,
            ForeColor = Theme.InkSecondary,
            BackColor = Theme.Surface,
            Location = new Point(16, 40),
            Size = new Size(420, 46)
        });

        Controls.Add(new Label
        {
            Text = "동의하지 않아도 모든 기능을 제한 없이 사용할 수 있으며,\r\n상단 [오류 보고] 버튼에서 언제든 설정을 변경할 수 있습니다.",
            Font = smallFont,
            ForeColor = Theme.InkMuted,
            BackColor = Color.Transparent,
            Location = new Point(24, 308),
            Size = new Size(448, 36)
        });

        var declineBtn = new RoundedButton
        {
            Text = currentConsent == null ? "동의하지 않음" : "수집 끄기",
            Tone = ButtonTone.Secondary,
            Font = bodyFont
        };
        declineBtn.SetBounds(220, 354, 120, 38);
        declineBtn.Click += delegate
        {
            ConsentGranted = false;
            DialogResult = DialogResult.Cancel;
            Close();
        };
        Controls.Add(declineBtn);

        var acceptBtn = new RoundedButton
        {
            Text = currentConsent == null ? "동의하고 시작" : "수집 켜기",
            Tone = ButtonTone.Primary,
            Font = sectionFont
        };
        acceptBtn.SetBounds(348, 354, 126, 38);
        acceptBtn.Click += delegate
        {
            ConsentGranted = true;
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(acceptBtn);

        AcceptButton = acceptBtn;
        CancelButton = declineBtn;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            titleFont.Dispose();
            sectionFont.Dispose();
            bodyFont.Dispose();
            smallFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
