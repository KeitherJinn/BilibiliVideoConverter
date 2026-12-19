using System.Windows;
using System.Windows.Controls;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

public partial class EditWindow : Window
{
    private readonly QueueRow _row;
    public EditWindow(QueueRow row)
    {
        _row = row;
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
        if (Preview != null) Preview.Text = Pick("文件名预览   ", "File name   ") + Names.Clean(TitleBox.Text);
    }
    private void RestoreTitle(object sender, RoutedEventArgs args) => TitleBox.Text = _row.Item.Title;
    private void Save(object sender, RoutedEventArgs args)
    {
        if (Names.Title(TitleBox.Text).Length == 0) { TitleBox.Focus(); return; }
        _row.Edit(TitleBox.Text, VideoTracks.SelectedIndex, AudioTracks.SelectedIndex);
        DialogResult = true;
    }
}
