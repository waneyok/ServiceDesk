using System;
using System.Windows;
using System.Windows.Media;

namespace ServiceDesk.Models
{
    /// <summary>
    /// Элемент горизонтальной диаграммы. Пропорции задаются через GridLength:
    /// StarWidth + RemainderStar = 100* — так полоса корректно масштабируется
    /// при любой ширине окна.
    /// </summary>
    public class BarItem
    {
        public string Label { get; set; }
        public int Value { get; set; }
        public double Percent { get; set; }
        public Brush Fill { get; set; }
        public Brush FillSoft { get; set; }

        public string ValueText { get { return Value.ToString(); } }

        public GridLength StarWidth
        {
            get
            {
                double p = Math.Max(0, Math.Min(100, Percent));
                if (p <= 0) return new GridLength(0, GridUnitType.Star);
                return new GridLength(p, GridUnitType.Star);
            }
        }

        public GridLength RemainderStar
        {
            get
            {
                double p = Math.Max(0, Math.Min(100, Percent));
                return new GridLength(Math.Max(0.01, 100 - p), GridUnitType.Star);
            }
        }
    }

    /// <summary>Плитка статистики на дашборде и в оверлее аналитики.</summary>
    public class StatTile
    {
        public string Title { get; set; }
        public string Value { get; set; }
        public string Hint { get; set; }
        public string IconKey { get; set; }
        public Brush Accent { get; set; }
        public Brush AccentSoft { get; set; }
    }

    /// <summary>Строка инвентарной статистики с прогресс-индикатором.</summary>
    public class EquipmentBar
    {
        public string Label { get; set; }
        public int Count { get; set; }
        public int Percent { get; set; }
        public Brush Fill { get; set; }
        public Brush FillSoft { get; set; }

        public string PercentText { get { return Percent + "%"; } }
        public string CountText { get { return Count + " ед."; } }

        public GridLength StarWidth
        {
            get
            {
                double p = Math.Max(0, Math.Min(100, Percent));
                if (p <= 0) return new GridLength(0, GridUnitType.Star);
                return new GridLength(p, GridUnitType.Star);
            }
        }

        public GridLength RemainderStar
        {
            get
            {
                double p = Math.Max(0, Math.Min(100, Percent));
                return new GridLength(Math.Max(0.01, 100 - p), GridUnitType.Star);
            }
        }
    }
}
