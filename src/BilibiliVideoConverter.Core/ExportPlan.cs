using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter.Core;

public enum Transfer { Copy, Pcm, Encode }

public sealed record PlannedTrack(Track Source, string Codec, Transfer Method, string? PcmCodec = null)
{
    internal static PlannedTrack Copy(Track source) => new(source, source.Codec, Transfer.Copy);
}

internal sealed record PlannedFile(string Extension, string Muxer, IReadOnlyList<PlannedTrack> Tracks);

// Both the UI preflight and the encoder use these exact decisions. Nothing falls back
// to an encoder after a muxing error, even for a codec the container normally accepts.
internal sealed record ExportPlan(IReadOnlyList<PlannedFile> Files, string Note, string? Problem)
{
    private static bool Mp4Video(string codec) => codec is "h264" or "hevc" or "av1" or "mpeg4" or "vp9" or "mpeg2video";
    private static bool Mp4Audio(string codec) => codec is "aac" or "mp3" or "alac" or "opus" or "flac" or "ac3" or "eac3";
    private static bool WavePcm(string codec) => codec is "pcm_u8" or "pcm_s16le" or "pcm_s24le" or "pcm_s32le"
        or "pcm_s64le" or "pcm_f32le" or "pcm_f64le";
    private static bool MkvVideo(string codec) => Mp4Video(codec) || codec is "ffv1" or "vp8" or "mpeg1video"
        or "theora" or "mjpeg" or "prores" or "huffyuv" or "wmv3" or "vc1" or "msmpeg4v3" or "dvvideo";
    private static bool MkvAudio(string codec) => Mp4Audio(codec) || WavePcm(codec) || codec is "vorbis"
        or "dts" or "truehd" or "mp2" or "mp1" or "wavpack" or "tta" or "mlp" or "pcm_s16be" or "pcm_s24be" or "pcm_s32be";

    public static ExportPlan Create(Selection selection, ExportSettings options)
    {
        var notes = new List<string>();
        var files = new List<PlannedFile>();
        ExportPlan Finish(string? error = null) => new(files, string.Join(" · ", notes), error);
        var audio = selection.Audio;
        if (audio == null && selection.Item.Audios.Count > 0 && selection.AudioIndex != -1)
            return Finish(Pick("所选音轨不存在，请重新选择。", "The selected audio track is unavailable. Select it again."));
        if (options.WantsVideo)
        {
            if (selection.Video is not { } video)
                return Finish(Pick("缺少视频轨，请选择仅导出音频。", "No video track. Choose Audio only."));
            if (audio != null && video.File != audio.File && video.Duration > 0 && audio.Duration > 0 &&
                Math.Abs(video.Duration - audio.Duration) > Math.Max(4, Math.Max(video.Duration, audio.Duration) * 0.04))
                return Finish(Pick("分离的音视频时长相差过大，请检查配对或切换轨道。", "Track durations differ too much. Check the pairing or change tracks."));

            bool mp4 = options.WantsMp4;
            string container = mp4 ? "MP4" : "MKV";
            bool videoCopy = mp4 ? options.Mp4Mode == VideoMode.Original && Mp4Video(video.Codec) : MkvVideo(video.Codec);
            bool audioCopy = audio == null || (mp4 ? options.AacKbps == 0 && Mp4Audio(audio.Codec) : MkvAudio(audio.Codec));
            if ((!mp4 || options.StrictLossless) && (!videoCopy || !audioCopy))
            {
                string codec = !videoCopy ? video.CodecName : audio!.CodecName;
                if (mp4 && (options.Mp4Mode != VideoMode.Original || options.AacKbps != 0))
                    return Finish(Pick("严格无损模式要求保留原画质和原音轨，不能指定转码。", "Strict lossless requires copying both tracks. Turn off transcoding."));
                string advice = mp4 ? Pick("可尝试 MKV。", "Try MKV.") : Pick("请选择其他轨道。", "Choose another track.");
                return Finish(Pick($"无法将 {codec} 直接封装到 {container}。", $"Cannot copy {codec} into {container}. ") + advice);
            }
            var tracks = new List<PlannedTrack> { videoCopy ? PlannedTrack.Copy(video) : new(video, "h264", Transfer.Encode) };
            if (!videoCopy && options.Mp4Mode == VideoMode.Original)
                notes.Add($"{video.CodecName} {Pick("将转为", "will be converted to")} H.264");
            if (audio == null) notes.Add(Pick("无声视频", "Silent video"));
            else
            {
                tracks.Add(audioCopy ? PlannedTrack.Copy(audio) : new(audio, "aac", Transfer.Encode));
                if (!audioCopy && options.AacKbps == 0)
                    notes.Add($"{audio.CodecName} {Pick("将转为", "will be converted to")} AAC");
                if (mp4 && options.AacKbps > ExportSettings.MaxAac(audio))
                    notes.Add($"{Pick("此音轨的 AAC 目标将限制为", "AAC bitrate for this track is limited to")} {ExportSettings.MaxAac(audio)} kbps");
            }
            files.Add(mp4 ? new(".mp4", "mp4", tracks) : new(".mkv", "matroska", tracks));
        }

        if (options.WantsAudio)
        {
            if (audio == null)
                return Finish(options.Sound == AudioFormat.Mp3
                    ? Pick("缺少音轨，无法生成 MP3。", "MP3 export requires an audio track.")
                    : Pick("缺少音轨，请仅导出视频或切换素材。", "No audio track. Choose Video only or another source."));
            var file = AudioFile(audio, options);
            if (file == null)
            {
                if (options.Sound == AudioFormat.M4a)
                    return Finish(Pick("M4A 仅复制 AAC 或 ALAC，请选择「原始音轨」或其他音轨。", "M4A copies AAC or ALAC only. Choose Original audio or another track."));
                return Finish(Pick($"暂不支持直接提取 {audio.CodecName}，请切换音轨。", $"Cannot extract {audio.CodecName} directly. Choose another track."));
            }
            var track = file.Tracks[0];
            if (options.StrictLossless && track.Method != Transfer.Copy)
                return Finish(Pick($"从 {audio.CodecName} 到 {options.Sound.ToString().ToUpperInvariant()} 需要转码。严格无损模式下请选「原始音轨」。",
                    $"{audio.CodecName} to {options.Sound.ToString().ToUpperInvariant()} requires encoding. Choose Original audio in strict lossless mode."));
            if (track.Method == Transfer.Pcm)
            {
                if (track.Codec is "flac" or "alac" && (audio.Channels > 8 || audio.Bits > 24))
                    return Finish(Pick("该音轨超过 8 声道或 24 位，请选 WAV 或原始音轨。", "The source exceeds 8 channels or 24 bits. Choose WAV or Original audio."));
                // The bundled ALAC encoder can silently move side speakers to the back.
                if (track.Codec == "alac" && audio.Channels > 2 &&
                    audio.ChannelLayout is not ("" or "unknown" or "3.0" or "4.0" or "5.0" or "5.1" or "6.1(back)" or "7.1(wide)"))
                    return Finish(Pick($"ALAC 无法保留 {audio.ChannelLayout} 声道布局，请选原始音轨、FLAC 或 WAV。",
                        $"ALAC cannot keep the {audio.ChannelLayout} channel layout. Choose Original audio, FLAC or WAV."));
                if (track.Codec is "flac" or "alac" && IsFloat(audio))
                    notes.Add(Pick("源音频解码为浮点采样，将按 24 位整数编码。保留原数据请选「原始音轨」。",
                        "Floating-point samples will be converted to 24-bit integers. Choose Original audio to keep the source data."));
            }
            if (options.EncodesMp3)
            {
                if (audio.Channels > 2) notes.Add(Pick("MP3 混为双声道", "MP3 will be mixed down to stereo"));
                int rate = options.SampleRate(audio.SampleRate);
                if (rate != audio.SampleRate) notes.Add($"{Pick("MP3 使用", "MP3 will use")} {rate / 1000d:0.###} kHz");
            }
            files.Add(file);
        }
        return Finish();
    }

    private static bool IsFloat(Track audio) => audio.SampleFormat is "flt" or "fltp" or "dbl" or "dblp";

    private static PlannedFile? AudioFile(Track a, ExportSettings options)
    {
        PlannedFile Copy(string extension, string muxer) => new(extension, muxer, [PlannedTrack.Copy(a)]);
        bool small = a.Bits is > 0 and <= 16 || a.Bits == 0 && a.SampleFormat is "s16" or "s16p" or "u8" or "u8p";
        string pcm = small ? "pcm_s16le" : "pcm_s24le";
        switch (options.Sound)
        {
            case AudioFormat.Mp3 when !options.StrictLossless || a.Codec != "mp3":
                return new(".mp3", "mp3", [new(a, "mp3", Transfer.Encode)]);
            case AudioFormat.M4a when a.Codec is not ("aac" or "alac"):
                return null;
            case AudioFormat.Flac when a.Codec != "flac":
                return new(".flac", "flac", [new(a, "flac", Transfer.Pcm, pcm)]);
            case AudioFormat.Alac when a.Codec != "alac":
                return new(".m4a", "ipod", [new(a, "alac", Transfer.Pcm, pcm)]);
            case AudioFormat.Wav when !WavePcm(a.Codec):
                string wave = a.SampleFormat switch
                {
                    "flt" or "fltp" => "pcm_f32le",
                    "dbl" or "dblp" => "pcm_f64le",
                    "s64" or "s64p" => "pcm_s64le",
                    "s32" or "s32p" when a.Bits is 0 or > 24 => "pcm_s32le",
                    _ => pcm
                };
                return new(".wav", "wav", [new(a, wave, Transfer.Pcm, wave)]);
        }
        return a.Codec switch
        {
            "aac" or "alac" => Copy(".m4a", "ipod"),
            "flac" => Copy(".flac", "flac"),
            "mp3" => Copy(".mp3", "mp3"),
            "opus" => Copy(".opus", "opus"),
            "vorbis" => Copy(".ogg", "ogg"),
            "ac3" => Copy(".ac3", "ac3"),
            "eac3" => Copy(".eac3", "eac3"),
            _ when WavePcm(a.Codec) => Copy(".wav", "wav"),
            _ when MkvAudio(a.Codec) => Copy(".mka", "matroska"),
            _ => null
        };
    }
}
