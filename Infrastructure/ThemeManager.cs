using System;
using System.Linq;
using System.Windows;

namespace ServiceDesk.Infrastructure
{
    public static class ThemeManager
    {
        public static bool IsDark { get; private set; } = true;

        public static void ApplyTheme(bool dark)
        {
            IsDark = dark;
            var dicts = Application.Current?.Resources?.MergedDictionaries;
            if (dicts == null) return;

            var uri = new Uri(dark ? "Styles/Colors.Dark.xaml" : "Styles/Colors.Light.xaml", UriKind.Relative);
            var existing = dicts.FirstOrDefault(d => d.Source != null && d.Source.OriginalString.Contains("Colors."));
            var next = new ResourceDictionary { Source = uri };

            if (existing != null)
            {
                int idx = dicts.IndexOf(existing);
                dicts[idx] = next;
            }
            else
            {
                dicts.Insert(0, next);
            }
        }

        public static void Toggle() => ApplyTheme(!IsDark);
    }
}
