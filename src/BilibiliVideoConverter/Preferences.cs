using System.IO;
using System.Text.Json;
using BilibiliVideoConverter.Core;

namespace BilibiliVideoConverter;

internal sealed class Preferences
{
    public string Cache { get; set; } = Scanner.DefaultCache;
    public ExportSettings Export { get; set; } = new(Scanner.DefaultOutput);
    private const string PreviousName = "Bilibili Video Converter";
    private static readonly string LocalData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string FileName = Path.Combine(LocalData, "BilibiliVideoConverter", "settings.json");

    public static Preferences Load()
    {
        try
        {
            // Read older installations once. Save only to the new path and never move any media.
            bool legacy = !File.Exists(FileName);
            string path = legacy ? Path.Combine(LocalData, PreviousName, "settings.json") : FileName;
            if (!File.Exists(path)) return new();
            var pref = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path));
            if (pref?.Export is null || string.IsNullOrWhiteSpace(pref.Cache) || !Path.IsPathFullyQualified(pref.Cache)) return new();
            string previousDefault = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), PreviousName);
            if (legacy && string.Equals(pref.Export.Directory, previousDefault, StringComparison.OrdinalIgnoreCase))
                pref.Export = pref.Export with { Directory = Scanner.DefaultOutput };
            pref.Export.Validate();
            return pref;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or ArgumentException) { return new(); }
    }
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            string temp = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, FileName, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
