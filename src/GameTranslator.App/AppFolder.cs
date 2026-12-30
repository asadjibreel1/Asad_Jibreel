using System.IO;

namespace GameTranslator.App;

/// <summary>Everything the app writes stays in one folder on this PC.</summary>
internal static class AppFolder
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameTranslator");

    public static string Model => Path.Combine(Root, "model");
    public static string Cache => Path.Combine(Root, "translations.jsonl");
    public static string Samples => Path.Combine(Root, "samples");

    public static void LogError(Exception error)
    {
        Directory.CreateDirectory(Samples);
        File.AppendAllText(Path.Combine(Samples, "errors.txt"), $"{DateTime.Now:u} {error}\n\n");
    }
}
