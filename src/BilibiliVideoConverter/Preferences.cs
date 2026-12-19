using System.IO;
using System.Text.Json;
using BilibiliVideoConverter.Core;

namespace BilibiliVideoConverter;

internal sealed class Preferences
{
    public string Cache { get; set; } = Scanner.DefaultCache;
    public ExportSettings Export { get; set; } = new(Scanner.DefaultOutput);
    public bool English { get; set; }
    public bool BlueTheme { get; set; }
    private const string PreviousName = "Bilibili Video Converter";
    private static readonly string LocalData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string DefaultFile = Path.Combine(LocalData, "BilibiliVideoConverter", "settings.json");
    private string _fileName;

    public Preferences() : this(DefaultFile) { }
    internal Preferences(string fileName) => _fileName = fileName;

    public static Preferences Load(string? fileName = null)
    {
        string target = fileName ?? DefaultFile;
        try
        {
            // Read older installations once. Save only to the new path and never move any media.
            bool legacy = fileName == null && !File.Exists(target);
            string path = legacy ? Path.Combine(LocalData, PreviousName, "settings.json") : target;
            if (!File.Exists(path)) return new(target);
            var pref = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path));
            if (pref?.Export is null || string.IsNullOrWhiteSpace(pref.Cache) || !Path.IsPathFullyQualified(pref.Cache)) return new(target);
            pref._fileName = target;
            string previousDefault = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), PreviousName);
            if (legacy && string.Equals(pref.Export.Directory, previousDefault, StringComparison.OrdinalIgnoreCase))
                pref.Export = pref.Export with { Directory = Scanner.DefaultOutput };
            pref.Export.Validate();
            return pref;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or ArgumentException) { return new(target); }
    }
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_fileName)!);
            string temp = _fileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, _fileName, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
