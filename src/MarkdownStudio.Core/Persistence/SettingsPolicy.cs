namespace MarkdownStudio.Core.Persistence;

/// <summary>Bounds and normalization rules for persisted settings.</summary>
public static class SettingsPolicy
{
    public const double MinEditorFontSize = 11;
    public const double MaxEditorFontSize = 28;
    public const double MinSplitRatio = 0.15;
    public const double MaxSplitRatio = 0.85;

    public static double ClampEditorFontSize(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinEditorFontSize, MaxEditorFontSize) : 15;

    public static double ClampSplitRatio(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinSplitRatio, MaxSplitRatio) : 0.5;

    /// <summary>Clamps all numeric settings in place and returns the same instance.</summary>
    public static AppSettings Normalize(AppSettings settings)
    {
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        settings.EditorFontSize = ClampEditorFontSize(settings.EditorFontSize);
        settings.SplitRatio = ClampSplitRatio(settings.SplitRatio);
        return settings;
    }
}
