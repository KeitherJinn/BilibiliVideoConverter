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
    private const string Fields = "stream=index,codec_name,codec_type,duration,width,height,sample_rate,channels,bit_rate,avg_frame_rate:stream_disposition=default,attached_pic:stream_tags=title,language:format=duration:format_tags=title";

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
            throw new InvalidDataException("文件分析超时，请检查文件和所在磁盘。");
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
                if (duration <= 0) duration = total;
                if (duration > 31_536_000 || duration < 0) duration = 0;
                tracks.Add(new Track(file, (int)s.Number("index"), kind == "video", s.Text("codec_name"), duration,
                    (long)s.Number("bit_rate"), (int)s.Number("width"), (int)s.Number("height"), frameRate,
                    (int)s.Number("sample_rate"), (int)s.Number("channels"), tags.Text("language"), Names.Title(tags.Text("title")),
                    disposition.Number("default") != 0));
            }
        }
        if (tracks.Count == 0) throw new InvalidDataException("没有可读的音视频轨道。");
        return new Probe(Names.Title(fmt.Child("tags").Text("title")), tracks);
    }

    internal static void AddInput(List<string> args, MediaFile file)
        => args.AddRange([.. Limits, "-i", file.Input]);

    internal Task EncodeAsync(List<string> args, Action<string> line, CancellationToken token)
        => RunAsync("ffmpeg", ["-hide_banner","-loglevel","error","-nostdin","-nostats","-xerror","-n",
            "-progress","pipe:1","-stats_period","0.25",.. args], line, token);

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
        using var process = Process.Start(start) ?? throw new InvalidOperationException("无法启动媒体引擎。");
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
                _ when stderr.Contains("No space left", StringComparison.OrdinalIgnoreCase) => "磁盘空间不足。",
                _ when stderr.Contains("Permission denied", StringComparison.OrdinalIgnoreCase) => "无法读写文件，请检查文件权限。",
                _ when stderr.Contains("moov atom not found") || stderr.Contains("Invalid data found") => "媒体文件不完整或格式不支持。",
                _ => command == "ffmpeg" ? "转换失败，请检查源文件或调整编码选项。" : "无法识别此文件。"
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
