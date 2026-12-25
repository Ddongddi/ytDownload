using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

internal sealed class TransferProgress
{
    private readonly bool split;
    private readonly long videoSize, audioSize;
    private readonly Queue<Sample> samples = new Queue<Sample>();
    private readonly Stopwatch clock = new Stopwatch();
    private Sample previous;
    private long videoBytes;
    private bool audio;

    private struct Sample
    {
        public double Seconds;
        public long Bytes;
    }

    public TransferProgress(bool split, string video, string audio)
    {
        this.split = split;
        long.TryParse(video, out videoSize);
        long.TryParse(audio, out audioSize);
    }

    public string Update(string[] fields, out string transfer)
    {
        transfer = null;
        if (fields.Length != 6) return "다운로드 중";
        bool finished = fields[1] == "finished";
        long bytes, size, fragment, count;
        long.TryParse(fields[2], out bytes);
        long.TryParse(fields[3], out size);
        long.TryParse(fields[4], out fragment);
        long.TryParse(fields[5], out count);
        bool combined = split && videoSize > 0 && audioSize > 0;
        string prefix = split && !combined ? (audio ? "음성 " : "영상 ") : "";
        double received = bytes;
        double total = size;
        if (combined)
        {
            received += videoBytes;
            total = (audio ? videoBytes : videoSize) + (double)audioSize;
        }
        bool complete = finished && (!combined || audio);
        string progress;
        if (complete) progress = "100%";
        else if (total > 0)
            progress = Percent(received, total);
        else if (count > 0)
            progress = "약 " + Percent(fragment, count);
        else
            progress = "다운로드 중";

        double rate = Measure(bytes);
        if (rate > 0)
        {
            transfer = FormatRate(rate);
            if (!finished && total > received)
            {
                var eta = TimeSpan.FromSeconds(Math.Ceiling((total - received) / rate));
                transfer += " · 남은 시간 " + eta.ToString(eta.TotalHours >= 1 ? @"hh\:mm\:ss" : @"mm\:ss");
            }
        }
        if (finished && split && !audio)
        {
            videoBytes = bytes;
            audio = true;
            samples.Clear();
            previous = new Sample();
            clock.Reset();
        }
        return prefix + progress;
    }

    private static string Percent(double received, double total)
    {
        double value = Math.Min(99.9, Math.Max(0, received * 100 / total));
        return value.ToString("0.0", CultureInfo.InvariantCulture) + "%";
    }

    // Average the bytes received over the last second, interpolating between
    // yt-dlp's progress samples rather than treating each callback as a second.
    private double Measure(long bytes)
    {
        if (!clock.IsRunning) clock.Start();
        double seconds = clock.Elapsed.TotalSeconds;
        samples.Enqueue(new Sample { Bytes = bytes, Seconds = seconds });
        // Short transfers may finish before a full second of samples exists.
        if (seconds < 0.25) return 0;
        if (seconds < 1) return bytes / seconds;
        double start = seconds - 1;
        while (samples.Peek().Seconds <= start) previous = samples.Dequeue();
        Sample right = samples.Peek();
        double offset = (start - previous.Seconds) / (right.Seconds - previous.Seconds);
        double previousBytes = previous.Bytes + (right.Bytes - previous.Bytes) * offset;
        return bytes - previousBytes;
    }

    private static string FormatRate(double bytes)
    {
        if (bytes >= 1048576) return (bytes / 1048576).ToString("0.00") + " MiB/s";
        if (bytes >= 1024) return (bytes / 1024).ToString("0.0") + " KiB/s";
        return bytes.ToString("0") + " B/s";
    }
}
