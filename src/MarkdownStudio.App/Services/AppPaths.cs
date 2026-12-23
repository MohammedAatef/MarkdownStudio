using System.IO;

namespace MarkdownStudio.App.Services;

public static class AppPaths
{
    public static string AppDataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MarkdownStudio");

    public static string LocalAppDataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MarkdownStudio");

    public static string SettingsFile { get; } = Path.Combine(AppDataDirectory, "settings.json");

    public static string SessionFile { get; } = Path.Combine(AppDataDirectory, "session.json");

    public static string LogsDirectory { get; } = Path.Combine(LocalAppDataDirectory, "logs");

    public static string WebView2UserDataDirectory { get; } = Path.Combine(LocalAppDataDirectory, "WebView2");

    public static string AssetsDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Assets");

    public static string PreviewDirectory { get; } = Path.Combine(AssetsDirectory, "preview");

    public static string PreviewCssFile { get; } = Path.Combine(PreviewDirectory, "preview.css");

    public static string WelcomeMarkdownFile { get; } = Path.Combine(AssetsDirectory, "Welcome.md");
}
