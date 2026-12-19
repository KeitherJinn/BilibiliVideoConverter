using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;
using BilibiliVideoConverter.Core;

namespace BilibiliVideoConverter;

public sealed class QueueRow : INotifyPropertyChanged
{
    private bool _selected = true;
    public QueueRow(MediaItem item)
    {
        Item = item;
        Name = item.Title;
        Cover = LoadCover(item.Cover);
        if (item.Videos.Count == 0) SetState("仅音频", "#7761B1");
        else if (item.Audios.Count == 0) SetState("无音轨", "#A65E13");
    }
    public MediaItem Item { get; }
    public string Name { get; private set; }
    public string Status { get; private set; } = "待导出";
    public string Extra { get; private set; } = "";
    public string Tone { get; private set; } = "#697C96";
    public int Video { get; private set; }
    public int Audio { get; private set; }
    public BitmapSource? Cover { get; }
    public string SourceKind => Item.IsCache ? "B 站缓存" : "本地文件";
    public Selection Choice => new(Item, Video, Audio, Name);
    public string Time => Names.Clock(Math.Max(Choice.Video?.Duration ?? 0, Choice.Audio?.Duration ?? 0));
    public string Description => string.Join("\n", new[] { Choice.Video?.Display, Choice.Audio?.Display, Item.Source }.Where(s => s != null));
    public string Details
    {
        get
        {
            var parts = new List<string>();
            if (Choice.Video is { } v) { parts.Add($"{v.Width} × {v.Height}"); parts.Add(v.CodecName); }
            if (Choice.Audio is { } a) { parts.Add($"{a.CodecName}  {a.SampleRate / 1000d:0.##} kHz"); }
            parts.Add(Names.Bytes(Item.Size));
            return string.Join("   ·   ", parts);
        }
    }
    public bool Selected
    {
        get => _selected;
        set
        {
            if (value == _selected) return;
            _selected = value;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }
    }
    public void Edit(string title, int video, int audio)
    {
        Name = Names.Title(title);
        Video = video; Audio = audio;
        SetState("待导出");
    }
    public void SetState(string text, string color = "#697C96", string extra = "")
    {
        Status = text; Tone = color; Extra = string.IsNullOrEmpty(extra) ? text : extra;
        PropertyChanged?.Invoke(this, new(null));
    }
    public event PropertyChangedEventHandler? PropertyChanged;

    private static BitmapSource? LoadCover(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > 16 * 1024 * 1024 || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            using var stream = info.OpenRead();
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 320;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }
}
