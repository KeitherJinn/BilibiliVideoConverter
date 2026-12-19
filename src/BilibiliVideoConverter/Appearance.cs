using System.Windows;
using System.Windows.Media;
using BilibiliVideoConverter.Core;

namespace BilibiliVideoConverter;

internal static class Appearance
{
    public static void ApplyTheme(bool blue)
    {
        void Brush(string key, string pinkColor, string blueColor)
        {
            var color = (Color)ColorConverter.ConvertFromString(blue ? blueColor : pinkColor);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Application.Current.Resources[key] = brush;
        }

        var brand = new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString(blue ? "#42D5F9" : "#FF80A6"),
            (Color)ColorConverter.ConvertFromString(blue ? "#008BCC" : "#E01D56"), 60);
        brand.Freeze();
        Application.Current.Resources["Brand"] = brand;
        Brush("Accent", "#DA3062", "#007EAD");
        Brush("AccentLight", "#FFF0F5", "#E2F6FF");
        Brush("AccentBorder", "#F0DBE5", "#A1DFF5");
        Brush("Dark", "#253147", "#00688F");
        Brush("Wash", "#F4F6FA", "#EFF8FD");
        Brush("CountBackground", "#E4E9F3", "#D2EFFB");
        Brush("CountText", "#58677D", "#006990");
        Brush("TagBackground", "#EFF3F9", "#E2F6FF");
        Brush("TagText", "#486080", "#016F96");
    }

    public static void ApplyLanguage(bool english)
    {
        MediaText.English = english;
        foreach (var (key, zh, en) in Labels)
            Application.Current.Resources["Ui." + key] = english ? en : zh;
    }

    private static readonly (string Key, string Zh, string En)[] Labels =
    [
        ("EditTracks", "修改名称和轨道", "Edit title and tracks"),
        ("RemoveItem", "从队列移除", "Remove from queue"),
        ("Theme", "主题", "Theme"),
        ("Language", "语言 / Language", "Language"),
        ("Pink", "樱花粉", "Blossom pink"),
        ("Blue", "天空蓝", "Sky blue"),
        ("HelpTip", "使用说明 (F1)", "Help (F1)"),
        ("Help", "使用说明", "Help"),
        ("Minimize", "最小化", "Minimize"),
        ("Maximize", "最大化或还原", "Maximize or restore"),
        ("Close", "关闭", "Close"),
        ("Queue", "转换队列", "Queue"),
        ("RescanTip", "重新读取 B 站缓存目录 (F5)", "Rescan the Bilibili source folder (F5)"),
        ("Rescan", "扫描缓存", "Rescan"),
        ("AddMedia", "添加素材", "Add media"),
        ("AddFiles", "添加文件…", "Add files…"),
        ("AddFolder", "添加文件夹…", "Add folder…"),
        ("ChangeSource", "更改 B 站缓存目录…", "Change Bilibili source…"),
        ("ChooseSource", "选择 B 站源目录", "Choose Bilibili source folder"),
        ("Change", "更改", "Change"),
        ("Source", "B 站源目录", "Bilibili source"),
        ("SelectAll", "全选", "Select all"),
        ("Clear", "清空队列", "Clear queue"),
        ("ClearTip", "只清除列表，保留源文件和导出结果", "Clear the queue and keep all files"),
        ("AddTip", "添加文件 (Ctrl+O)", "Add files (Ctrl+O)"),
        ("Browse", "选择文件", "browse"),
        ("Drag", "拖入视频或缓存文件夹，或", "Drop videos or folders here, or"),
        ("Empty", "未找到视频？可手动指定 B 站的离线缓存位置。", "No videos found? Choose the folder with your offline videos."),
        ("ChooseCache", "选择缓存文件夹", "Choose source folder"),
        ("Details", "查看详情", "Details"),
        ("Private", "本地处理，文件不会上传", "Files stay on this device"),
        ("Settings", "导出设置", "Export settings"),
        ("Reset", "恢复默认", "Reset"),
        ("VideoOnly", "视频文件", "Video"),
        ("AudioOnly", "音频文件", "Audio"),
        ("VideoOnlyTip", "导出视频文件，包含所选音轨", "Save a video file including the selected audio track"),
        ("AudioOnlyTip", "仅保存独立音频文件", "Save a separate audio file only"),
        ("Both", "同时导出", "Both"),
        ("VideoFormat", "视频格式", "Video format"),
        ("AudioFormat", "音频格式", "Audio format"),
        ("OriginalAudio", "原始音轨", "Original audio"),
        ("M4a", "M4A · 直封", "M4A · Copy"),
        ("Strict", "严格无损模式", "Strict lossless"),
        ("StrictTip", "只复制所选轨道，强制校验 SHA-256。需要转码时停止。", "Copy selected tracks and require SHA-256 checks. Stop if encoding is needed."),
        ("Verify", "逐轨校验 SHA-256", "Verify SHA-256"),
        ("VerifyTip", "比对直封轨道的编码数据或目标精度的 PCM。其他转码会完整解码并记录输出哈希。", "Compare copied data or PCM at the target precision. For other encodes, decode the result and record its hash."),
        ("Report", "校验报告", "Report"),
        ("ReportTitle", "逐轨校验报告", "Track verification"),
        ("CopyReport", "复制报告", "Copy report"),
        ("FileHash", "校验成品", "Check files"),
        ("Recheck", "重新校验", "Verify again"),
        ("ReportClose", "关闭", "Close"),
        ("Expected", "参考值", "Reference"),
        ("HashOutput", "输出值", "Output"),
        ("Mp4Video", "MP4 视频", "MP4 video"),
        ("VideoCodec", "视频编码", "Video encoding"),
        ("CopyVideo", "保留原画质 · 优先直接封装", "Keep original video when possible"),
        ("VideoCrf", "H.264 · 恒定质量 (CRF)", "H.264 · Constant quality (CRF)"),
        ("VideoTarget", "H.264 · 自定义目标码率", "H.264 · Target bitrate"),
        ("VideoParameter", "视频质量或码率", "Video quality or bitrate"),
        ("Mp4Audio", "MP4 音频", "MP4 audio"),
        ("CopyAudio", "保留原音轨 · 优先直接封装", "Keep original audio when possible"),
        ("AudioTarget", "AAC · 自定义目标码率", "AAC · Target bitrate"),
        ("AacBitrate", "AAC 目标码率", "AAC target bitrate"),
        ("Mp3Quality", "MP3 音质", "MP3 quality"),
        ("Mp3Mode", "MP3 编码模式", "MP3 encoding mode"),
        ("CBR", "固定码率 CBR", "Fixed (CBR)"),
        ("VBR", "可变码率 VBR", "Variable (VBR)"),
        ("ABR", "平均码率 ABR", "Average (ABR)"),
        ("Mp3Fixed", "MP3 固定码率", "MP3 fixed bitrate"),
        ("Mp3Level", "MP3 质量等级", "MP3 quality level"),
        ("Mp3Average", "MP3 平均码率", "MP3 average bitrate"),
        ("Output", "保存位置", "Save to"),
        ("OpenFolder", "打开文件夹", "Open folder"),
        ("ChooseOutput", "选择保存位置", "Choose output folder"),
        ("NamingHint", "按视频标题命名，重名时自动编号", "Uses the title and numbers duplicate names"),
        ("Export", "开始导出", "Export"),
        ("TitleTracks", "名称与轨道", "Title and tracks"),
        ("ExportName", "导出名称", "Export name"),
        ("RestoreTitle", "还原标题", "Restore title"),
        ("VideoTrack", "视频轨道", "Video track"),
        ("AudioTrack", "音频轨道", "Audio track"),
        ("SourcePath", "源文件位置", "Source location"),
        ("Cancel", "取消", "Cancel"),
        ("Confirm", "确定", "OK"),
    ];
}
