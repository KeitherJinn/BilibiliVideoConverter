using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace BilibiliVideoConverter.Core;

public sealed class Engine(string toolFolder)
{
    private readonly string _folder = Path.GetFullPath(toolFolder);
    private static readonly string[] Limits =
    [
        "-protocol_whitelist", "file,subfile",
        "-format_whitelist", "mov,matroska,avi,flv,asf,mpeg,mpegts,mp3,flac,wav,ogg,aac,ac3,eac3,dts,ape,aiff"
    ];
    private const string Fields = "stream=index,codec_name,codec_type,duration,start_time,width,height,sample_rate,channels,bit_rate,avg_frame_rate,sample_fmt,bits_per_raw_sample,bits_per_sample,channel_layout:stream_disposition=default,attached_pic:stream_tags=title,language,DURATION:format=duration,format_name:format_tags=title";

    public async Task<Probe> ProbeAsync(string path, CancellationToken token)
    {
        var file = MediaFile.Open(path);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        string result;
        try
        {
            result = await RunAsync("ffprobe", ["-v", "error", .. Limits, "-show_entries", Fields, "-of", "json", file.Input], null, timeout.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new InvalidDataException(MediaText.Pick("文件分析超时，请检查文件和所在磁盘。", "Analysis timed out. Check the file and drive."));
        }
        using var json = JsonDocument.Parse(result);
        var fmt = json.RootElement.Child("format");
        var total = fmt.Number("duration");
        var tracks = new List<Track>();
        if (json.RootElement.TryGetProperty("streams", out var list))
        {
            foreach (var s in list.EnumerateArray())
            {
                string kind = s.Text("codec_type");
                var disposition = s.Child("disposition");
                if (kind is not ("audio" or "video") || disposition.Number("attached_pic") != 0) continue;
                var tags = s.Child("tags");
                var fps = s.Text("avg_frame_rate").Split('/');
                double frameRate = fps.Length == 2 && int.TryParse(fps[0], out var n) && int.TryParse(fps[1], out var d) && d > 0 ? (double)n / d : 0;
                double duration = s.Number("duration");
                // Matroska often stores a per-track end timestamp instead of duration.
                // The overall container length can include a much longer audio tail.
                if (duration <= 0 && tags.Text("DURATION").Split(':') is [var hh, var mm, var ss] &&
                    int.TryParse(hh, out int h) && h is >= 0 and < 8760 && int.TryParse(mm, out int m) && m is >= 0 and < 60 &&
                    double.TryParse(ss, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 0 and < 60)
                    duration = h * 3600 + m * 60 + seconds - s.Number("start_time");
                if (duration <= 0) duration = total;
                if (duration > 31_536_000 || duration < 0) duration = 0;
                tracks.Add(new Track(file, (int)s.Number("index"), kind == "video", s.Text("codec_name"), duration,
                    (long)s.Number("bit_rate"), (int)s.Number("width"), (int)s.Number("height"), frameRate,
                    (int)s.Number("sample_rate"), (int)s.Number("channels"), tags.Text("language"), Names.Title(tags.Text("title")),
                    disposition.Number("default") != 0, s.Text("sample_fmt"),
                    (int)Math.Max(s.Number("bits_per_raw_sample"), s.Number("bits_per_sample")), s.Text("channel_layout")));
            }
        }
        if (tracks.Count == 0) throw new InvalidDataException(MediaText.Pick("没有可读的音视频轨道。", "No readable audio or video tracks found."));
        return new Probe(Names.Title(fmt.Child("tags").Text("title")), tracks) { Container = fmt.Text("format_name") };
    }

    internal static void AddInput(List<string> args, MediaFile file)
        => args.AddRange([.. Limits, "-i", file.Input]);

    internal Task EncodeAsync(List<string> args, Action<string> line, CancellationToken token)
        => RunAsync("ffmpeg", ["-hide_banner","-loglevel","error","-nostdin","-nostats","-xerror","-n",
            "-progress","pipe:1","-stats_period","0.25",.. args], line, token);

    // One explicit map per digest. Version 2 includes the payload size, so an empty
    // stream can never pass by comparing two hashes of zero bytes.
    internal async Task<string> HashAsync(Track track, string? pcmCodec, bool checkDecode, CancellationToken token)
    {
        List<string> args = ["-v", "error", "-nostdin", "-xerror"];
        AddInput(args, track.File);
        string map = $"0:{track.Index}";
        args.AddRange(["-map", map, "-c", pcmCodec ?? "copy", "-f", "streamhash", "-format_version", "2", "-hash", "SHA256", "-"]);
        if (checkDecode) args.AddRange(["-map", map, "-f", "null", "-"]);
        string output = await RunAsync("ffmpeg", args, null, token).ConfigureAwait(false);
        var rows = output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(row => !row.StartsWith('#')).ToArray();
        var parts = rows.Length == 1 ? rows[0].Split(',', StringSplitOptions.TrimEntries) : [];
        if (parts.Length != 3 || parts[0] != "0" || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long size)
            || size <= 0 || parts[2].Length != 64 || !parts[2].All(char.IsAsciiHexDigit))
            throw new InvalidDataException(MediaText.Pick("未能读取有效的轨道 SHA-256 值。", "Could not read a valid track SHA-256 digest."));
        return parts[2].ToLowerInvariant();
    }

    private async Task<string> RunAsync(string command, IEnumerable<string> args, Action<string>? line, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(Path.Combine(_folder, command + ".exe"))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = _folder
        };
        start.Environment.Remove("FFREPORT");
        foreach (string arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException(MediaText.Pick("无法启动媒体引擎。", "Could not start the media engine."));
        using var registration = token.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        });
        var errors = DrainAsync(process.StandardError, 8192, null);
        var output = DrainAsync(process.StandardOutput, 4 * 1024 * 1024, line);
        await process.WaitForExitAsync().ConfigureAwait(false);
        var stderr = await errors;
        var stdout = await output;
        token.ThrowIfCancellationRequested();
        if (process.ExitCode != 0)
        {
            string reason = stderr switch
            {
                _ when stderr.Contains("No space left", StringComparison.OrdinalIgnoreCase) =>
                    MediaText.Pick("磁盘空间不足。", "Not enough disk space."),
                _ when stderr.Contains("Permission denied", StringComparison.OrdinalIgnoreCase) =>
                    MediaText.Pick("无法读写文件，请检查文件权限。", "Cannot read or write the file. Check its permissions."),
                _ when stderr.Contains("moov atom not found") || stderr.Contains("Invalid data found") =>
                    MediaText.Pick("媒体文件不完整或格式不支持。", "The media file is incomplete or its format is unsupported."),
                _ => command == "ffmpeg"
                    ? MediaText.Pick("转换失败，请检查源文件或调整编码选项。", "Conversion failed. Check the source file or adjust the encoding settings.")
                    : MediaText.Pick("无法识别此文件。", "Unrecognized file format.")
            };
            throw new InvalidDataException(reason + (string.IsNullOrWhiteSpace(stderr) ? "" : "\n" + stderr.Trim()));
        }
        return stdout;
    }

    private static async Task<string> DrainAsync(StreamReader reader, int limit, Action<string>? progress)
    {
        var buffer = new StringBuilder();
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (progress != null) progress(line);
            else if (buffer.Length < limit) buffer.AppendLine(line);
        }
        return buffer.ToString();
    }
}

internal static class JsonValues
{
    public static JsonElement Child(this JsonElement obj, string key)
        => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value) ? value : default;
    public static string Text(this JsonElement obj, string key)
    {
        var v = obj.Child(key);
        return v.ValueKind is JsonValueKind.String or JsonValueKind.Number ? v.ToString() : "";
    }
    public static double Number(this JsonElement obj, string key)
        => double.TryParse(obj.Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : 0;
}
