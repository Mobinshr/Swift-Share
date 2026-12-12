using System.Windows;

namespace SwiftShare;

internal static class AppLocalization
{
    private static string _language = "fa";
    internal static string CurrentLanguage => _language;

    internal static void Apply(string language)
    {
        _language = language == "en" ? "en" : "fa";
        var resources = Application.Current.Resources;
        resources.MergedDictionaries.Clear();
        resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/SwiftShare;component/Strings.{_language}.xaml", UriKind.Absolute)
        });

        var direction = _language == "fa" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        foreach (Window window in Application.Current.Windows)
            window.FlowDirection = direction;
    }

    internal static string T(string persian, string english) =>
        _language == "en" ? english : persian;
}