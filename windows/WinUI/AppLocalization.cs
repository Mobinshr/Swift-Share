namespace SwiftShare.WinUI;

internal static class AppLocalization
{
    private static string _language = "fa";

    internal static string CurrentLanguage => _language;

    internal static void Apply(string? language)
    {
        _language = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase)
            ? "en"
            : "fa";
    }

    internal static string T(string persian, string english) =>
        _language == "en" ? english : persian;
}