namespace BilibiliVideoConverter.Core;

public static class MediaText
{
    // The desktop app changes language between jobs. Scans and exports run on worker threads.
    private static volatile bool _english;
    public static bool English { get => _english; set => _english = value; }

    public static string Pick(string zh, string en) => English ? en : zh;
}
