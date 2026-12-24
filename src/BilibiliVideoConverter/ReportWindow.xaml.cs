using System.ComponentModel;
using System.Windows;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

public partial class ReportWindow : Window
{
    private readonly QueueRow _row;
    private readonly Exporter _exporter;
    private CancellationTokenSource? _check;
    private bool _closing;
    internal bool CheckedFiles { get; private set; }

    internal ReportWindow(QueueRow row, Engine engine)
    {
        _row = row;
        _exporter = new(engine);
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 20);
        Height = Math.Min(Math.Min(Height, 245 + 86 * row.Report!.Files.Count + 107 * row.Report.TrackCount),
            SystemParameters.WorkArea.Height - 20);
        TitleText.Text = row.Name;
        TitleText.ToolTip = row.Name;
        Refresh();
    }

    private void Refresh()
    {
        var result = _row.Report!;
        ReportList.ItemsSource = ReportText.Sections(result);
        Summary.Text = ReportText.Summary(result);
        CheckButton.Content = FindResource(result.Verified ? "Ui.Recheck" : "Ui.FileHash");
        CopyButton.Content = FindResource("Ui.CopyReport");
        CopyButton.IsEnabled = true;
        Notice.Visibility = _row.CheckError == null ? Visibility.Collapsed : Visibility.Visible;
        Notice.Text = _row.CheckError;
        Notice.ToolTip = _row.CheckError;
        ReportList.Opacity = _row.CheckError == null ? 1 : 0.65;
        if (_row.CheckError != null)
            Summary.Text = Pick("本次复核失败。下方保留上次结果。", "Recheck failed. The previous results are shown below.");
    }

    private async void CheckReport(object sender, RoutedEventArgs e)
    {
        if (_check != null) { _check.Cancel(); return; }
        using var stop = new CancellationTokenSource();
        _check = stop;
        CopyButton.IsEnabled = false;
        CheckButton.Content = FindResource("Ui.Cancel");
        Notice.Visibility = Visibility.Collapsed;
        Summary.Text = Pick("正在读取成品…", "Reading the exported files…");
        var progress = new Progress<ExportProgress>(p => { if (_check == stop) Summary.Text = p.Stage; });
        try
        {
            var result = await _exporter.RecheckAsync(_row.Report!, stop.Token, progress);
            CheckedFiles = true;
            _row.SetReport(result);
            _check = null;
            Refresh();
            Summary.Text = Pick("复核通过   ·   ", "Verified   ·   ") + Summary.Text;
        }
        catch (OperationCanceledException)
        {
            _check = null;
            Refresh();
            Summary.Text = Pick("校验已取消，保留上次结果。", "Check canceled. Previous results are unchanged.");
        }
        catch (Exception ex)
        {
            CheckedFiles = true;
            _check = null;
            _row.SetReport(_row.Report!, ex.Message);
            Refresh();
        }
        finally { if (_closing) Close(); }
    }

    private void CopyReport(object sender, RoutedEventArgs e)
    {
        bool includePaths = PathsBox.IsChecked == true;
        string text = ReportText.Format(_row.Report!, includePaths);
        if (_row.CheckError != null) text = Summary.Text + (includePaths ? "\n" + _row.CheckError : "") + "\n\n" + text;
        try
        {
            Clipboard.SetText(text);
            CopyButton.Content = Pick("已复制", "Copied");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            CopyButton.Content = Pick("请重试", "Try again");
        }
    }

    private void CloseReport(object sender, RoutedEventArgs e) => Close();
    private void ClosingReport(object? sender, CancelEventArgs e)
    {
        if (_check == null) return;
        e.Cancel = _closing = true;
        _check.Cancel();
    }
}
