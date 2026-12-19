using System.Windows;
using System.Windows.Controls;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

public partial class MainWindow
{
    private bool Strict => StrictBox.IsChecked == true;
    private bool Mp4Options => !Strict && Kind != OutputKind.Audio && ContainerBox.SelectedIndex == (int)VideoFormat.Mp4;
    private bool Mp3Options => !Strict && Kind != OutputKind.Video && SoundBox.SelectedIndex == (int)AudioFormat.Mp3;
    private bool _verifyBeforeStrict = true;
    private bool _restoreMp3;

    private void Apply(ExportSettings spec)
    {
        _ready = false;
        Both.IsChecked = spec.Kind == OutputKind.Both;
        VideoOnly.IsChecked = spec.Kind == OutputKind.Video;
        AudioOnly.IsChecked = spec.Kind == OutputKind.Audio;
        ContainerBox.SelectedIndex = (int)spec.Container;
        SoundBox.SelectedIndex = (int)spec.Sound;
        StrictBox.IsChecked = spec.StrictLossless;
        VerifyBox.IsChecked = spec.CheckHashes;
        _verifyBeforeStrict = spec.VerifyHashes;
        _restoreMp3 = false;
        AudioModeBox.SelectedIndex = (int)spec.Mp3Mode;
        AudioRate.SelectedIndex = spec.Mp3Mode == AudioMode.Cbr ? Math.Max(0, Array.IndexOf(ExportSettings.StandardRates, spec.Mp3Value)) : 0;
        AudioQuality.SelectedIndex = spec.Mp3Mode == AudioMode.Vbr ? Math.Clamp(spec.Mp3Value, 0, 9) : 0;
        AbrValue.Text = spec.Mp3Mode == AudioMode.Abr ? spec.Mp3Value.ToString() : "256";
        _lastVideo = VideoModeBox.SelectedIndex = (int)spec.Mp4Mode;
        VideoValue.Text = spec.VideoValue.ToString();
        AacModeBox.SelectedIndex = spec.AacKbps == 0 ? 0 : 1;
        AacValue.Text = spec.AacKbps == 0 ? "320" : spec.AacKbps.ToString();
        VideoPanel.IsExpanded = spec.Mp4Mode != VideoMode.Original || spec.AacKbps != 0;
        SetFolder(spec.Directory);
        _ready = true;
        RefreshSettings();
    }

    private static int Numeric(TextBox box, string label)
    {
        if (int.TryParse(box.Text, out int n) && n >= 0) return n;
        throw new ArgumentException(Pick($"请输入正确的{label}。", $"Enter a valid value for {label}."));
    }

    private ExportSettings GetSettings()
    {
        var audio = (AudioMode)AudioModeBox.SelectedIndex;
        var video = Mp4Options ? (VideoMode)VideoModeBox.SelectedIndex : VideoMode.Original;
        int value = audio switch
        {
            AudioMode.Cbr => ExportSettings.StandardRates[AudioRate.SelectedIndex],
            AudioMode.Vbr => AudioQuality.SelectedIndex,
            _ => Mp3Options ? Numeric(AbrValue, Pick("平均码率", "average bitrate")) : 256
        };
        int quality = video == VideoMode.Original ? 18 : Numeric(VideoValue, Pick("视频参数", "video quality or bitrate"));
        int aac = Mp4Options && AacModeBox.SelectedIndex == 1 ? Numeric(AacValue, Pick("AAC 码率", "AAC bitrate")) : 0;
        if (Mp4Options && AacModeBox.SelectedIndex == 1 && aac == 0)
            throw new ArgumentException(Pick("AAC 目标码率不能为 0。", "AAC bitrate must be above zero."));
        var result = new ExportSettings(_output, Kind, audio, value, video, quality, aac,
            (VideoFormat)ContainerBox.SelectedIndex, (AudioFormat)SoundBox.SelectedIndex, Strict, VerifyBox.IsChecked == true);
        result.Validate();
        return result;
    }

    private void SaveSettings()
    {
        try { _prefs.Export = GetSettings(); }
        catch (ArgumentException) { _prefs.Export = _prefs.Export with { Directory = _output }; }
        _prefs.Save();
    }

    private void OptionsChanged(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _ready = false;
        if (sender == StrictBox)
        {
            if (Strict)
            {
                _verifyBeforeStrict = VerifyBox.IsChecked == true;
                VerifyBox.IsChecked = true;
                _restoreMp3 = SoundBox.SelectedIndex == (int)AudioFormat.Mp3;
                if (_restoreMp3) SoundBox.SelectedIndex = (int)AudioFormat.Original;
            }
            else
            {
                VerifyBox.IsChecked = _verifyBeforeStrict;
                if (_restoreMp3) SoundBox.SelectedIndex = (int)AudioFormat.Mp3;
                _restoreMp3 = false;
            }
        }
        if (sender == SoundBox) _restoreMp3 = false;
        if (_lastVideo != VideoModeBox.SelectedIndex)
        {
            _lastVideo = VideoModeBox.SelectedIndex;
            VideoValue.Text = _lastVideo == 2 ? "8000" : "18";
        }
        _ready = true;
        RefreshSettings();
        UpdateList();
    }

    private void RefreshSettings()
    {
        bool video = Kind != OutputKind.Audio, audio = Kind != OutputKind.Video;
        VideoFormatPanel.Visibility = Vis(video);
        AudioFormatPanel.Visibility = Vis(audio);
        VideoColumn.Width = new GridLength(video ? 0.88 : 0, GridUnitType.Star);
        AudioColumn.Width = new GridLength(audio ? 1.12 : 0, GridUnitType.Star);
        FormatGap.Width = new GridLength(video && audio ? 9 : 0);
        VerifyBox.IsEnabled = !Strict;
        VideoPanel.Visibility = Vis(Mp4Options);
        VideoPanel.SetResourceReference(ForegroundProperty, _lastVideo > 0 || AacModeBox.SelectedIndex == 1 ? "Accent" : "Gray");
        VideoHeader.Text = _lastVideo > 0 || AacModeBox.SelectedIndex == 1
            ? Pick("MP4 编码设置 · 已启用转码", "MP4 settings · Encoding on")
            : Pick("MP4 编码设置 · 优先直接封装", "MP4 settings · Prefer stream copy");
        VideoExtra.Visibility = Vis(_lastVideo > 0);
        VideoUnit.Text = _lastVideo == 1 ? "CRF  (0 – 51)" : "kbps";
        AacExtra.Visibility = Vis(AacModeBox.SelectedIndex == 1);
        AudioPanel.Visibility = Vis(Mp3Options);
        var mode = (AudioMode)AudioModeBox.SelectedIndex;
        AudioRate.Visibility = Vis(mode == AudioMode.Cbr);
        AudioQuality.Visibility = Vis(mode == AudioMode.Vbr);
        AbrExtra.Visibility = Vis(mode == AudioMode.Abr);

        var hints = new List<string>();
        if (Strict)
            hints.Add(Pick("只复制所选轨道并比对 SHA-256。需要转码或校验失败时停止。", "Copy selected tracks and compare SHA-256. Stop on a required encode or failed check."));
        if (Mp4Options && _lastVideo == 1) hints.Add(Pick("CRF 越低画质越高，建议 18。", "Lower CRF gives higher quality. Try 18."));
        if (Mp4Options && _lastVideo == 2) hints.Add(Pick("目标码率按内容浮动，分辨率保持不变。", "Actual bitrate varies. Resolution stays the same."));
        if (Mp4Options && !audio && _lastVideo == 0) hints.Add(Pick("兼容轨道直接复制，其他轨道转为 H.264 或 AAC。", "Compatible tracks are copied. Other tracks are converted to H.264 or AAC."));
        if (Mp4Options && AacModeBox.SelectedIndex == 1) hints.Add(Pick("AAC 上限取决于音轨采样率和声道数。", "The AAC limit depends on sample rate and channel count."));
        if (video && !Strict && !Mp4Options) hints.Add(Pick("MKV 仅直接封装，保留所选画面与音轨。", "MKV copies selected video and audio tracks without encoding."));
        if (Mp3Options)
            hints.Add(mode switch
            {
                AudioMode.Abr => Pick("输入 8–320 kbps 的整数，实际均值随内容变化。", "Enter 8–320 kbps. The actual average varies."),
                AudioMode.Vbr => Pick("V0 音质最高，V9 文件最小。码率随内容变化。", "V0 gives the best quality. V9 makes the smallest files."),
                _ when AudioRate.SelectedIndex >= 0 && ExportSettings.StandardRates[AudioRate.SelectedIndex] is 8 or 16 or 24 or 144 =>
                    Pick("该档位会自动匹配较低的采样率。", "This setting requires a lower sample rate."),
                _ => Pick("MP3 是有损编码。保留源音质可选「原始音轨」。", "MP3 is lossy. Choose Original audio to keep the source quality.")
            });
        else if (audio)
            hints.Add((AudioFormat)SoundBox.SelectedIndex switch
            {
                AudioFormat.Original => Pick("原始音轨自动选择后缀，AAC 和 ALAC 保存为 M4A。", "Original audio selects the extension automatically. AAC and ALAC use M4A."),
                AudioFormat.M4a => Pick("M4A 仅直接复制 AAC 或 ALAC 音轨。", "M4A copies AAC or ALAC tracks only."),
                _ when Strict => Pick("独立音频必须与源编码匹配。", "The audio format must match the source codec."),
                AudioFormat.Wav => Pick("WAV 使用未压缩 PCM，保留采样率和声道数，文件较大。", "WAV stores uncompressed PCM at the original sample rate and channel count. Files can be large."),
                _ => Pick("同编码优先复制。转码使用 16 或 24 位 PCM，无法恢复源音频已丢失的细节。", "Matching codecs are copied. Encoding uses 16- or 24-bit PCM and cannot restore lost detail.")
            });
        Hint.Text = string.Join(" ", hints);
    }
}
