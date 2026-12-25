using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

internal sealed class Download
{
    public static readonly string[] Formats = {
        "MP4 · 최고 화질", "MP4 · 최대 1080p", "MP4 · 최대 720p", "MP4 · 최대 480p",
        "음원 · 원본 코덱", "음원 · MP3"
    };

    public readonly string Url;
    public bool Playlist;
    public bool WaitBeforeDownload;
    public string Folder;
    public int Format;
    public string LastFile;
    public string Error;
    public bool Limited;
    public volatile bool Cancelled;
    public int Completed;
    public int Failed;
    public int Index;
    public string Title;
    public string Progress;
    public string RetryItems;
    private int total;
    private int current;
    private readonly List<int> failedIndices = new List<int>();
    private bool unknownFailure;
    private bool itemFailed;
    private bool itemOpen;
    private readonly ChildProcess process = new ChildProcess();
    private readonly ChildProcess probe = new ChildProcess();
    private TransferProgress transferProgress;
    private string staging;
    private string ffprobe;
    private static readonly int[] Heights = { 0, 1080, 720, 480 };

    public Download(string url)
    {
        Url = url;
        var uri = new Uri(url);
        Playlist = uri.AbsolutePath.TrimEnd('/').EndsWith("/playlist", StringComparison.OrdinalIgnoreCase);
    }

    public void Cancel()
    {
        Cancelled = true;
        process.Cancel();
        probe.Cancel();
    }

    public IEnumerable<string> Arguments(Tools tools)
    {
        var args = new List<string> {
            "--ignore-config", "--no-plugin-dirs", "--no-simulate", "--no-overwrites", "--windows-filenames",
            "--no-abort-on-error", "--no-colors", "--encoding", "utf-8", "--newline", "--progress",
            "--progress-delta", "0.4", "--concurrent-fragments", "1", "--sleep-requests", "1",
            "--retries", "0",
            "--extractor-retries", "0", "--fragment-retries", "0", "--abort-on-unavailable-fragments",
            "--ffmpeg-location", Path.GetDirectoryName(tools.Paths[Tools.Ffmpeg]),
            "--js-runtimes", "deno:" + tools.Paths[Tools.Deno],
            "--paths", ffprobe == null ? Folder : staging,
            "--paths", "temp:" + staging, "--output", "%(title).100s [%(id)s].%(ext)s",
            "--print", "before_dl:YT_ITEM\t%(playlist_index)s\t%(n_entries)s\t%(requested_formats.1.format_id)s\t%(requested_formats.0.filesize)s\t%(requested_formats.1.filesize)s\t%(title)s",
            "--print", "after_move:YT_FILE\t%(filepath)s",
            "--progress-template", "download:YT_PROGRESS\t%(progress.status)s\t%(progress.downloaded_bytes)s\t%(progress.total_bytes)s\t%(progress.fragment_index)s\t%(progress.fragment_count)s",
            "--progress-template", "postprocess:YT_CONVERT",
            Playlist ? "--yes-playlist" : "--no-playlist"
        };
        if (Playlist || WaitBeforeDownload)
            args.AddRange(new[] { "--sleep-interval", "5", "--max-sleep-interval", "10" });
        if (Playlist) args.Add("--lazy-playlist");
        if (!string.IsNullOrEmpty(RetryItems)) args.AddRange(new[] { "--playlist-items", RetryItems });
        if (Format < 4)
        {
            string height = Format == 0 ? "" : "[height<=" + Heights[Format] + "]";
            string fallback = Format == 0 ? "" : "/best[ext=mp4][height<=?" + Heights[Format] + "]";
            args.AddRange(new[] {
                "--format", "bestvideo[ext=mp4]" + height + "+bestaudio[ext=m4a]/best[ext=mp4]" + height + fallback,
                "--merge-output-format", "mp4"
            });
        }
        else
        {
            args.AddRange(new[] { "--format", "bestaudio/best", "--extract-audio",
                "--audio-format", Format == 5 ? "mp3" : "best" });
            if (Format == 5) args.AddRange(new[] { "--audio-quality", "0" });
        }
        args.Add("--");
        args.Add(Url);
        return args;
    }

    public static bool OtherDownloaderRunning()
    {
        var running = Process.GetProcessesByName("yt-dlp");
        try
        {
            using (var self = Process.GetCurrentProcess())
            {
                foreach (var p in running)
                {
                    try { if (!p.HasExited && p.SessionId == self.SessionId) return true; }
                    catch (InvalidOperationException) { }
                }
                return false;
            }
        }
        finally { foreach (var p in running) p.Dispose(); }
    }

    public void Run(Tools tools, Action<string, string> update)
    {
        // Only this run owns this directory. Completed files go to Folder as
        // each playlist entry finishes, so cancellation can clean up safely.
        staging = Path.Combine(Folder, ".ytDownload-" + Guid.NewGuid().ToString("N"));
        if (Format > 0 && Format < 4)
        {
            // Direct MP4 links often lack height metadata. Verify the actual stream
            // before publishing the file, without touching an existing download.
            ffprobe = Path.Combine(Path.GetDirectoryName(tools.Paths[Tools.Ffmpeg]), "ffprobe.exe");
        }
        Directory.CreateDirectory(staging);
        try { RunDownload(tools, update); }
        finally { CleanStaging(); }
    }

    private void CleanStaging()
    {
        // Windows may still be releasing file handles after the job exits.
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(staging)) File.Delete(file);
                Directory.Delete(staging);
                return;
            }
            catch (DirectoryNotFoundException) { return; }
            catch (IOException ex)
            {
                if (attempt == 4) throw new IOException("임시 파일 정리 실패: " + staging, ex);
                Thread.Sleep(100);
            }
        }
    }

    private void RunDownload(Tools tools, Action<string, string> update)
    {
        using (process)
        {
            int code = process.Run(tools.Paths[Tools.Downloader], Arguments(tools),
                line => ReadLine(line, update));
            if (Cancelled || Limited) return;
            if (itemOpen && !itemFailed) RecordFailure();
            if (code != 0 && Failed == 0) RecordFailure();
            if (Completed == 0 && Failed == 0) RecordFailure();
            if (Failed != 0 && string.IsNullOrEmpty(Error))
                Error = "완료된 파일을 찾지 못했습니다. 링크와 형식을 확인하세요.";
            if (Playlist && !unknownFailure && failedIndices.Count > 0)
                RetryItems = string.Join(",", failedIndices);
            else RetryItems = null;
        }
    }

    private string Publish(string file)
    {
        if (ffprobe == null) return file;
        if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(file)), staging, StringComparison.OrdinalIgnoreCase))
            throw new IOException("임시 저장 경로를 확인할 수 없습니다.");
        int height = 0;
        int result;
        using (probe)
        {
            result = probe.Run(ffprobe, new[] {
                "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=height",
                "-of", "csv=p=0", file
            }, line => int.TryParse(line, out height));
        }
        if (Cancelled) return null;
        if (result != 0 || height <= 0 || height > Heights[Format])
        {
            File.Delete(file);
            Error = height > 0 ? "영상 높이 " + height + "p가 선택한 상한을 초과합니다." : "영상 해상도를 확인할 수 없습니다.";
            return null;
        }
        string destination = Path.Combine(Folder, Path.GetFileName(file));
        if (File.Exists(destination)) File.Delete(file);
        else File.Move(file, destination);
        return destination;
    }

    private void RecordFailure()
    {
        Failed++;
        itemFailed = true;
        if (itemOpen && current > 0) failedIndices.Add(current);
        else unknownFailure = true;
    }

    private void ReadLine(string line, Action<string, string> update)
    {
        if (Cancelled || Limited) return;
        string transfer = null;
        if (line.StartsWith("YT_ITEM\t", StringComparison.Ordinal))
        {
            if (itemOpen && !itemFailed) RecordFailure();
            string[] parts = line.Split(new[] { '\t' }, 7);
            if (parts.Length != 7) return;
            int.TryParse(parts[1], out current);
            int.TryParse(parts[2], out total);
            Index = current > 0 ? current : Completed + Failed + 1;
            transferProgress = new TransferProgress(parts[3] != "NA", parts[4], parts[5]);
            Title = parts[6];
            itemOpen = true;
            itemFailed = false;
            Progress = Playlist || WaitBeforeDownload ? "전송 대기" : "준비 중";
        }
        else if (line.StartsWith("YT_FILE\t", StringComparison.Ordinal))
        {
            string file = line.Substring(8);
            if (File.Exists(file)) file = Publish(file);
            if (File.Exists(file))
            {
                LastFile = file;
                Completed++;
            }
            else if (!itemFailed) RecordFailure();
            itemOpen = false;
            Progress = file == null ? "실패" : "저장됨";
        }
        else if (line.StartsWith("YT_PROGRESS\t", StringComparison.Ordinal))
        {
            if (!itemOpen || transferProgress == null) return;
            Progress = transferProgress.Update(line.Split('\t'), out transfer);
        }
        else if (line.StartsWith("YT_CONVERT", StringComparison.Ordinal))
        {
            if (!itemOpen) return;
            Progress = "변환 중";
        }
        else if (line.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase) ||
                 line.StartsWith("WARNING:", StringComparison.OrdinalIgnoreCase))
        {
            if (Regex.IsMatch(line, @"\b429\b|too many requests|rate.limit|not a bot|temporarily blocked",
                RegexOptions.IgnoreCase))
            {
                Limited = true;
                Error = "요청 제한이 감지되었습니다. 잠시 후 다시 시도하세요.\r\n" + line;
                process.Cancel();
                return;
            }
            if (!line.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase)) return;
            Error = line;
            if (!itemOpen || !itemFailed) RecordFailure();
            if (line.Contains("Requested format is not available"))
                Error = "선택한 형식이나 화질을 사용할 수 없습니다.\r\n" + line;
        }
        else return;
        string position = Playlist && Index > 0 ? Index + (total > 0 ? "/" + total : "") + " · " : "";
        update(position + Progress, transfer);
    }
}
