using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ServiceDesk.Infrastructure
{
    /// <summary>Строковый ключ иконки → Geometry из ресурсов приложения.</summary>
    public class IconDataConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string key = value as string;
            if (string.IsNullOrWhiteSpace(key)) return Geometry.Empty;

            try
            {
                var app = Application.Current;
                if (app != null && app.TryFindResource(key) is Geometry g)
                    return g;
            }
            catch { }

            return Geometry.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
