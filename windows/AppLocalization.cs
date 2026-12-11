using System.Windows;

namespace SwiftShare;

internal static class AppLocalization
{
    internal static void Apply(string language)
    {
        var selected = language == "en" ? "en" : "fa";
        var resources = Application.Current.Resources;
        resources.MergedDictionaries.Clear();
        resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/SwiftShare;component/Strings.{selected}.xaml", UriKind.Absolute)
        });

        var direction = selected == "fa" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        foreach (Window window in Application.Current.Windows)
            window.FlowDirection = direction;
    }

    internal static string T(string persian, string english) =>
        AppPreferences.Load().Language == "en" ? english : persian;
}