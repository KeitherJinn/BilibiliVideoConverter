using System.Globalization;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter.Core;

public static class VideoEncoding
{
    public static string Id(VideoEncoder encoder) => encoder switch
    {
        VideoEncoder.Nvidia => "h264_nvenc",
        VideoEncoder.Intel => "h264_qsv",
        VideoEncoder.Amd => "h264_amf",
        _ => "libx264"
    };

    internal static void Append(List<string> args, ExportSettings options)
    {
        var encoder = options.Encoder;
        string quality = options.Mp4Mode == VideoMode.Quality
            ? options.VideoValue.ToString(CultureInfo.InvariantCulture) : "18";
        args.AddRange(["-c:v", Id(encoder), "-fps_mode:v", "passthrough"]);
        if (encoder == VideoEncoder.Software) args.AddRange(["-preset", "medium", "-threads:v", "0"]);
        else args.AddRange(["-pix_fmt", "nv12"]);
        if (options.Mp4Mode == VideoMode.Bitrate) args.AddRange(["-b:v", options.VideoValue + "k"]);
        else switch (encoder)
        {
            case VideoEncoder.Nvidia: args.AddRange(["-rc", "constqp", "-qp", quality]); break;
            case VideoEncoder.Intel: args.AddRange(["-global_quality", quality]); break;
            case VideoEncoder.Amd: args.AddRange(["-rc", "cqp", "-qp_i", quality, "-qp_p", quality, "-qp_b", quality]); break;
            default: args.AddRange(["-crf", quality]); break;
        }
    }

    // Listing an encoder only confirms that FFmpeg was compiled with it. Open a real device.
    public static async Task<bool> AvailableAsync(Engine engine, VideoEncoder encoder, CancellationToken token = default)
    {
        if (encoder == VideoEncoder.Software) return true;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            await engine.EncodeAsync(["-f", "lavfi", "-i", "color=black:s=320x180:r=24", "-frames:v", "3",
                "-pix_fmt", "nv12", "-c:v", Id(encoder), "-b:v", "1200k", "-f", "null", "-"], _ => { }, deadline.Token)
                .ConfigureAwait(false);
            return true;
        }
        catch (InvalidDataException) { return false; }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return false; }
    }

    public static string Unavailable(VideoEncoder encoder) => Pick(
        $"{Id(encoder)} 无法使用。请检查显卡与驱动，或选择 CPU。", $"{Id(encoder)} is unavailable. Check the GPU and driver or select CPU.");
}
