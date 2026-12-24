using System.Windows;
using System.Windows.Media;
using BilibiliVideoConverter.Core;

namespace BilibiliVideoConverter;

internal static class Appearance
{
    public static bool IsDark { get; private set; }
    public static void ApplyTheme(bool blue, int brightness = 0)
    {
        IsDark = brightness == 1 || brightness == 2 && SystemDark();
        bool night = IsDark;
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
        Brush("Accent", "#D32358", "#00759F");
        Brush("AccentLight", "#FFF0F5", "#E2F6FF");
        Brush("AccentBorder", "#F0DBE5", "#A1DFF5");
        Brush("Dark", "#253147", "#00688F");
        Brush("Wash", "#F4F6FA", "#EFF8FD");
        Brush("CountBackground", "#E4E9F3", "#D2EFFB");
        Brush("CountText", "#58677D", "#006990");
        Brush("TagBackground", "#EFF3F9", "#E2F6FF");
        Brush("TagText", "#486080", "#016F96");
        void Shade(string key, string light, string dark) => Brush(key, night ? dark : light, night ? dark : light);
        Shade("Ink", "#192338", "#F0F4FC");
        Shade("Gray", "#58677D", "#C1CDE1");
        Shade("Muted", "#64738B", "#A6B6D2");
        Shade("Stroke", "#DEE4EE", "#3C4B63");
        Shade("Surface", "#FFFFFF", "#1C2738");
        Shade("Input", "#FBFCFE", "#152032");
        Shade("Tray", "#F0F3F8", "#121C2D");
        Shade("Hover", "#E9EDF4", "#30425C");
        Shade("Cover", "#DFE6F2", "#32425D");
        Shade("Positive", "#04715A", "#69E2BE");
        Shade("PositiveFill", "#DCF7EB", "#12463F");
        Shade("Caution", "#91500B", "#FFD088");
        Shade("CautionFill", "#FFF3DC", "#48361D");
        Shade("Failure", "#B52743", "#FF8A9F");
        Brush("PrimaryFill", "#D32358", "#00759F");
        if (night)
        {
            Brush("Wash", "#101725", "#0E1926");
            Brush("Accent", "#FF89AD", "#5DD7FF");
            Brush("AccentLight", "#47263A", "#133C51");
            Brush("AccentBorder", "#8C455F", "#306B8A");
            Brush("CountBackground", "#333A52", "#173D55");
            Brush("CountText", "#E9D7EB", "#A5E8FF");
            Brush("TagBackground", "#2B3850", "#173D55");
            Brush("TagText", "#CCDAF1", "#A5E8FF");
            Brush("Dark", "#9C2D53", "#00688F");
        }
    }

    private static bool SystemDark()
    {
        try
        {
            return Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        { return false; }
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
        ("Brightness", "明暗模式", "Appearance"),
        ("Light", "浅色", "Light"),
        ("Night", "深色", "Dark"),
        ("System", "跟随系统", "System"),
        ("Compact", "紧凑", "Compact"),
        ("History", "历史记录", "History"),
        ("HistoryTitle", "导出历史", "Export history"),
        ("HistoryTip", "查看本机导出历史与校验记录 (Ctrl+H)", "View local export history and reports (Ctrl+H)"),
        ("SaveHistory", "在本机保存导出历史", "Save local history"),
        ("Forget", "移除记录", "Forget"),
        ("ClearHistory", "清空历史", "Clear history"),
        ("HistoryHelp", "关闭后停止保存和自动匹配历史，保留已有记录。", "Turn off recording and automatic history matches without removing existing records."),
        ("KeepFiles", "仅移除历史记录，保留源文件和成品。", "Forgetting records keeps source and exported files."),
        ("Changed", "缺失或已变化", "Missing or changed"),
        ("Unverified", "未校验", "Unchecked"),
        ("HistoryQuery", "搜索标题、BV 号、UP 主或路径", "Search title, BV ID, uploader or path"),
        ("Audit", "深度查重", "Deep check"),
        ("AuditTip", "逐轨检查整个队列与当前保存目录中的目标格式，不会写入媒体文件 (Ctrl+D)", "Compare all queue items with the requested formats in the output folder without writing media (Ctrl+D)"),
        ("Fill", "只补缺失文件", "Fill missing only"),
        ("FillTip", "导出前按当前规格和 SHA-256 逐轨核对，只生成缺少的文件。", "Check current settings and track hashes before export. Create only missing files."),
        ("Filters", "队列筛选", "Filter queue"),
        ("All", "全部", "All"),
        ("Pending", "待导出", "Pending"),
        ("Existing", "已存在", "Existing"),
        ("Partial", "部分导出", "Partial"),
        ("Failure", "失败", "Failed"),
        ("MissingVideo", "仅缺视频", "Video missing"),
        ("MissingAudio", "仅缺音频", "Audio missing"),
        ("Suspect", "疑似重复", "Possible match"),
        ("Unmatched", "未导出", "No matches"),
        ("FilterEmpty", "当前筛选没有结果，切换到「全部」可查看完整队列。", "No results. Select All to see the full queue."),
        ("FilterTip", "统计按目标格式计算。橙色为文件名推测，深度查重后按内容更新。仅导出筛选结果中勾选的项目。", "Counts use target formats. Orange indicates possible matches pending a deep check. Only visible selected items are exported."),
        ("Template", "文件命名与目录", "Naming and folders"),
        ("Pattern", "文件名模板", "File name template"),
        ("TemplateHint", "点击插入字段，缺失的字段会留空", "Click to insert a field. Missing fields are blank."),
        ("InsertTitle", "标题", "Title"),
        ("Uploader", "UP 主", "Uploader"),
        ("Part", "分 P", "Part"),
        ("PartTitle", "分 P 标题", "Part title"),
        ("Date", "日期", "Date"),
        ("Exclude", "扫描时排除保存目录", "Exclude output folder from scans"),
        ("Hardware", "H.264 编码器", "H.264 encoder"),
        ("Cpu", "CPU · 软件编码", "CPU · Software"),
        ("TestGpu", "检测", "Test"),
        ("GpuQuality", "H.264 · 硬件质量", "H.264 · Hardware quality"),
        ("Paths", "复制时含完整路径", "Include full paths"),
        ("Privacy", "默认只复制文件名。勾选后将包含完整的本机路径。", "Copies file names only by default. Enable to include full local paths."),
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
        ("FindExports", "查找成品", "Find exports"),
        ("FindTip", "按标题查找保存位置中的视频和独立音频 (Ctrl+F)", "Find video and audio files in the output folder by title (Ctrl+F)"),
        ("QueryTitle", "输入标题或关键词", "Search titles or keywords"),
        ("FileType", "文件类型", "File type"),
        ("AllFiles", "全部类型", "All types"),
        ("Refresh", "刷新", "Refresh"),
        ("Reveal", "定位文件", "Show in folder"),
        ("Deselect", "取消勾选此项", "Deselect this item"),
        ("MatchNotice", "仅「已核验」代表内容匹配。文件名和历史只作提示。", "Only verified files passed the content check. Other results are hints."),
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
        ("NamingHint", "按命名模板保存，重名时自动编号", "Uses the template and numbers duplicate names"),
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
