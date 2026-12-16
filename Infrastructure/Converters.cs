using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ServiceDesk.Infrastructure
{
    internal static class BadgePalette
    {
        public static SolidColorBrush Get(bool bg, string lightBg, string lightFg, string darkBg, string darkFg)
        {
            string hex = ThemeManager.IsDark ? (bg ? darkBg : darkFg) : (bg ? lightBg : lightFg);
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    /// <summary>Цвета бейджей статусов заявок.</summary>
    public class StatusBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string status = value as string ?? string.Empty;
            bool bg = !(parameter != null && parameter.ToString() == "fg");

            switch (status)
            {
                case "Новая": return BadgePalette.Get(bg, "#FFE8F2FE", "#FF1B6FD1", "#262688EB", "#FF71AAEB");
                case "В работе": return BadgePalette.Get(bg, "#FFF2E9FF", "#FF6A17D9", "#268B5CF6", "#FFA78BFA");
                case "Ожидает": return BadgePalette.Get(bg, "#FFFFF4E5", "#FFB25E04", "#24FFA000", "#FFFFB833");
                case "Решена": return BadgePalette.Get(bg, "#FFE6F7EF", "#FF0B8A50", "#244BB34B", "#FF5AD15A");
                case "Закрыта": return BadgePalette.Get(bg, "#FFEEF1F6", "#FF5B6480", "#FF2C2D2E", "#FF93969A");
                default: return BadgePalette.Get(bg, "#FFEEF1F6", "#FF5B6480", "#FF2C2D2E", "#FF93969A");
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Цвета бейджей приоритетов заявок.</summary>
    public class PriorityBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string p = value as string ?? string.Empty;
            bool bg = !(parameter != null && parameter.ToString() == "fg");

            switch (p)
            {
                case "Критический": return BadgePalette.Get(bg, "#FFFEECEB", "#FFD32F2F", "#26E64646", "#FFFF6B6B");
                case "Высокий": return BadgePalette.Get(bg, "#FFFFEDE6", "#FFD2460F", "#24FF7A2F", "#FFFF9955");
                case "Средний": return BadgePalette.Get(bg, "#FFFFF4E5", "#FFB25E04", "#24FFA000", "#FFFFB833");
                case "Низкий": return BadgePalette.Get(bg, "#FFE6F7EF", "#FF0B8A50", "#244BB34B", "#FF5AD15A");
                default: return BadgePalette.Get(bg, "#FFEEF1F6", "#FF5B6480", "#FF2C2D2E", "#FF93969A");
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Цвета бейджей статусов оборудования.</summary>
    public class EquipmentStatusBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string s = value as string ?? string.Empty;
            bool bg = !(parameter != null && parameter.ToString() == "fg");

            switch (s)
            {
                case "В работе": return BadgePalette.Get(bg, "#FFE6F7EF", "#FF0B8A50", "#244BB34B", "#FF5AD15A");
                case "На складе": return BadgePalette.Get(bg, "#FFE8F2FE", "#FF1B6FD1", "#262688EB", "#FF71AAEB");
                case "В ремонте": return BadgePalette.Get(bg, "#FFFFF4E5", "#FFB25E04", "#24FFA000", "#FFFFB833");
                case "Списано": return BadgePalette.Get(bg, "#FFFEECEB", "#FFD32F2F", "#26E64646", "#FFFF6B6B");
                default: return BadgePalette.Get(bg, "#FFEEF1F6", "#FF5B6480", "#FF2C2D2E", "#FF93969A");
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Цвета бейджей типов действий журнала аудита.</summary>
    public class ActionBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string a = value as string ?? string.Empty;
            bool bg = !(parameter != null && parameter.ToString() == "fg");

            if (a.StartsWith("Создание", StringComparison.OrdinalIgnoreCase))
                return BadgePalette.Get(bg, "#FFE6F7EF", "#FF0B8A50", "#244BB34B", "#FF5AD15A");
            if (a.StartsWith("Смена статуса", StringComparison.OrdinalIgnoreCase))
                return BadgePalette.Get(bg, "#FFE8F2FE", "#FF1B6FD1", "#262688EB", "#FF71AAEB");
            if (a.StartsWith("Назначение", StringComparison.OrdinalIgnoreCase))
                return BadgePalette.Get(bg, "#FFF2E9FF", "#FF6A17D9", "#268B5CF6", "#FFA78BFA");
            if (a.StartsWith("Изменение приоритета", StringComparison.OrdinalIgnoreCase))
                return BadgePalette.Get(bg, "#FFFFEDE6", "#FFD2460F", "#24FF7A2F", "#FFFF9955");
            return BadgePalette.Get(bg, "#FFEEF1F6", "#FF5B6480", "#FF2C2D2E", "#FF93969A");
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Тип действия аудита → короткая аббревиатура для иконки-кружка.</summary>
    public class ActionShortConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string a = value as string ?? string.Empty;

            if (a.StartsWith("Создание", StringComparison.OrdinalIgnoreCase)) return "NEW";
            if (a.StartsWith("Смена статуса", StringComparison.OrdinalIgnoreCase)) return "ST";
            if (a.StartsWith("Назначение", StringComparison.OrdinalIgnoreCase)) return "AS";
            if (a.StartsWith("Изменение приоритета", StringComparison.OrdinalIgnoreCase)) return "PR";
            if (a.StartsWith("Удаление", StringComparison.OrdinalIgnoreCase)) return "DEL";
            return "LOG";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>RoleId → цвет бейджа роли.</summary>
    public class RoleBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int roleId = 0;
            try { if (value != null) roleId = System.Convert.ToInt32(value); }
            catch { }

            bool bg = !(parameter != null && parameter.ToString() == "fg");

            switch (roleId)
            {
                case 1: return BadgePalette.Get(bg, "#FFF2E9FF", "#FF6A17D9", "#268B5CF6", "#FFA78BFA");
                case 2: return BadgePalette.Get(bg, "#FFFFEDE6", "#FFD2460F", "#24FF7A2F", "#FFFF9955");
                case 3: return BadgePalette.Get(bg, "#FFE8F2FE", "#FF1B6FD1", "#262688EB", "#FF71AAEB");
                default: return BadgePalette.Get(bg, "#FFEEF1F6", "#FF5B6480", "#FF2C2D2E", "#FF93969A");
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>bool → Visibility (parameter=invert — инвертировать).</summary>
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = value is bool && (bool)value;
            if (parameter != null && parameter.ToString() == "invert") flag = !flag;
            return flag ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is Visibility && (Visibility)value == Visibility.Visible;
        }
    }

    /// <summary>Непустая строка → Visible.</summary>
    public class StringToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool has = !string.IsNullOrWhiteSpace(value as string);
            if (parameter != null && parameter.ToString() == "invert") has = !has;
            return has ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>null → Visible (или Collapsed при parameter=normal).</summary>
    public class NullToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isNull = value == null;
            if (parameter != null && parameter.ToString() == "invert") isNull = !isNull;
            return isNull ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Обратный bool.</summary>
    public class InverseBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return !(value is bool && (bool)value);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return !(value is bool && (bool)value);
        }
    }

    /// <summary>Процент → ширина полосы прогресса в пикселях (задаётся ActualWidth*percent).</summary>
    public class PercentToWidthConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length < 2) return 0d;
            double total, percent;
            if (!TryDouble(values[0], out total) || !TryDouble(values[1], out percent)) return 0d;
            if (total <= 0 || double.IsNaN(total)) return 0d;
            double w = total * Math.Max(0, Math.Min(100, percent)) / 100.0;
            return w < 0 ? 0 : w;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        private static bool TryDouble(object o, out double d)
        {
            d = 0;
            if (o == null) return false;
            try { d = System.Convert.ToDouble(o, CultureInfo.InvariantCulture); return true; }
            catch { return false; }
        }
    }
}
