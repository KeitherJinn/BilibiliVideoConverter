using System.Globalization;
using System.Text.RegularExpressions;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter.Core;

public static partial class FileNaming
{
    public const string Default = "{title}";

    [GeneratedRegex(@"\{(title|uploader|bv|part|partTitle|date)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Fields();

    public static void Validate(string template)
    {
        if (string.IsNullOrWhiteSpace(template) || template.Length > 200 ||
            !Fields().IsMatch(template) || Fields().Replace(template, "").IndexOfAny(['{', '}']) >= 0)
            throw new ArgumentException(Pick("命名模板应包含有效字段，例如 {title}，最多 200 个字符。",
                "Use at least one valid field such as {title} in a template of up to 200 characters."));
    }

    // Expand once so braces in media metadata can never become instructions or paths.
    public static string Render(Selection selection, string template, DateOnly? date = null)
    {
        Validate(template);
        var item = selection.Item;
        string value = Fields().Replace(template, m => m.Groups[1].Value switch
        {
            "title" => selection.Name,
            "uploader" => item.Uploader,
            "bv" => item.BvId,
            "part" => item.Part,
            "partTitle" => item.PartTitle,
            "date" => (date ?? DateOnly.FromDateTime(DateTime.Now)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => ""
        });
        if (value.Trim(' ', '.', '-', '_', '[', ']', '(', ')', '【', '】').Length == 0) return selection.Name;
        return Names.Title(value);
    }

    public static string Stem(Selection selection, ExportSettings settings) =>
        Names.ExportStem(Render(selection, settings.NameTemplate), settings.Directory);
}
