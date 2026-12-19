using System.IO;
using System.Text.Json;
using BilibiliVideoConverter.Core;

namespace BilibiliVideoConverter;

internal sealed class Preferences
{
    public string Cache { get; set; } = Scanner.DefaultCache;
    public ExportSettings Export { get; set; } = new(Scanner.DefaultOutput);
    private static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Bilibili Video Converter", "settings.json");

    public static Preferences Load()
    {
        try
        {
            if (!File.Exists(FileName)) return new();
            var pref = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FileName));
            if (pref?.Export is null || string.IsNullOrWhiteSpace(pref.Cache) || !Path.IsPathFullyQualified(pref.Cache)) return new();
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
