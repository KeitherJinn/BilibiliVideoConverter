using System.Windows;
using System.Windows.Controls;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

public partial class EditWindow : Window
{
    private readonly QueueRow _row;
    private readonly string? _output;
    private readonly string _template;
    public EditWindow(QueueRow row) : this(row, null) { }
    internal EditWindow(QueueRow row, string? output) : this(row, output, FileNaming.Default) { }
    internal EditWindow(QueueRow row, string? output, string template)
    {
        _row = row;
        _output = output;
        _template = template;
        InitializeComponent();
        TitleBox.Text = row.Name;
        SourcePath.Text = row.Item.Source;
        SourcePath.ToolTip = row.Description;
        Bind(VideoTracks, row.Item.Videos, row.Video);
        Bind(AudioTracks, row.Item.Audios, row.Audio);
    }
    private static void Bind(ComboBox box, IReadOnlyList<Track> tracks, int index)
    {
        box.ItemsSource = tracks.Count > 0 ? tracks.Select((t, i) => $"{i + 1}    {t.Display}").ToArray() : [Pick("无", "None")];
        box.IsEnabled = tracks.Count > 1;
        box.SelectedIndex = index;
        box.ToolTip = string.Join("\n", tracks.Select((t, i) => $"{i + 1}   {t.Display}"));
    }
    private void PreviewName(object sender, TextChangedEventArgs args)
    {
        if (Preview == null) return;
        try
        {
            var name = FileNaming.Render(new(_row.Item, _row.Video, _row.Audio, TitleBox.Text), _template);
            Preview.Text = Pick("文件名预览   ", "File name   ") +
                (_output == null ? Names.Clean(name) : Names.ExportStem(name, _output));
        }
        catch (ArgumentException ex) { Preview.Text = ex.Message; }
    }
    private void RestoreTitle(object sender, RoutedEventArgs args) => TitleBox.Text = _row.Item.Title;
    private void Save(object sender, RoutedEventArgs args)
    {
        if (Names.Title(TitleBox.Text).Length == 0) { TitleBox.Focus(); return; }
        _row.Edit(TitleBox.Text, VideoTracks.SelectedIndex, AudioTracks.SelectedIndex);
        DialogResult = true;
    }
}
