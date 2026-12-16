using System;
using System.Windows;
using System.Windows.Media;

namespace ServiceDesk.Infrastructure
{
    /// <summary>
    /// Общие правила геометрии окон:
    ///  — окно всегда помещается в рабочую область экрана (без панели задач);
    ///  — при нехватке высоты окно ужимается, содержимое прокручивается;
    ///  — окно не выезжает за границы монитора.
    /// </summary>
    public static class WindowLayout
    {
        /// <summary>Подписывает окно на авто-подгонку под рабочую область экрана.</summary>
        public static void FitToScreen(Window window, double margin = 16)
        {
            if (window == null) return;

            window.Loaded += (s, e) => Apply(window, margin);
            window.SizeChanged += (s, e) => Apply(window, margin);
        }

        /// <summary>Ограничивает размер окна рабочей областью и удерживает его внутри экрана.</summary>
        public static void Apply(Window window, double margin = 16)
        {
            if (window == null) return;

            Rect work = WorkArea(window);
            if (work.Width <= 0 || work.Height <= 0) return;

            double maxW = Math.Max(320, work.Width - margin * 2);
            double maxH = Math.Max(240, work.Height - margin * 2);

            // Максимальные размеры — чтобы SizeToContent не вышел за экран.
            if (window.MaxWidth <= 0 || window.MaxWidth > maxW) window.MaxWidth = maxW;
            if (window.MaxHeight <= 0 || window.MaxHeight > maxH) window.MaxHeight = maxH;

            if (window.Width > maxW) window.Width = maxW;
            if (window.Height > maxH) window.Height = maxH;

            ClampPosition(window, work);
        }

        /// <summary>Удерживает окно в пределах рабочей области.</summary>
        public static void ClampPosition(Window window, Rect? area = null)
        {
            if (window == null) return;

            Rect work = area ?? WorkArea(window);
            if (work.Width <= 0 || work.Height <= 0) return;
            if (double.IsNaN(window.Left) || double.IsNaN(window.Top)) return;
            if (window.WindowState != WindowState.Normal) return;

            double w = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
            double h = window.ActualHeight > 0 ? window.ActualHeight : window.Height;
            if (double.IsNaN(w) || double.IsNaN(h) || w <= 0 || h <= 0) return;

            const double edge = 8;

            if (window.Left + w > work.Right - edge)
                window.Left = Math.Max(work.Left + edge, work.Right - edge - w);
            if (window.Top + h > work.Bottom - edge)
                window.Top = Math.Max(work.Top + edge, work.Bottom - edge - h);
            if (window.Left < work.Left + edge) window.Left = work.Left + edge;
            if (window.Top < work.Top + edge) window.Top = work.Top + edge;
        }

        /// <summary>Рабочая область монитора, на котором находится окно (в DIP).</summary>
        public static Rect WorkArea(Window window)
        {
            try
            {
                var screen = ScreenFor(window);
                if (screen != null) return ToDip(screen.WorkingArea, window);
            }
            catch
            {
                // Ниже — запасной вариант.
            }

            return SystemParameters.WorkArea;
        }

        private static System.Windows.Forms.Screen ScreenFor(Window window)
        {
            if (window != null)
            {
                var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                if (handle != IntPtr.Zero)
                    return System.Windows.Forms.Screen.FromHandle(handle);

                if (window.Owner != null && window.Owner.IsLoaded)
                {
                    var ownerHandle = new System.Windows.Interop.WindowInteropHelper(window.Owner).Handle;
                    if (ownerHandle != IntPtr.Zero)
                        return System.Windows.Forms.Screen.FromHandle(ownerHandle);
                }
            }

            return System.Windows.Forms.Screen.PrimaryScreen;
        }

        private static Rect ToDip(System.Drawing.Rectangle r, Window window)
        {
            double sx = 1, sy = 1;

            try
            {
                Visual visual = window;
                var source = PresentationSource.FromVisual(visual);
                if (source != null && source.CompositionTarget != null)
                {
                    sx = source.CompositionTarget.TransformToDevice.M11;
                    sy = source.CompositionTarget.TransformToDevice.M22;
                }
                else if (Application.Current != null && Application.Current.MainWindow != null)
                {
                    var main = PresentationSource.FromVisual(Application.Current.MainWindow);
                    if (main != null && main.CompositionTarget != null)
                    {
                        sx = main.CompositionTarget.TransformToDevice.M11;
                        sy = main.CompositionTarget.TransformToDevice.M22;
                    }
                }
            }
            catch { }

            if (sx <= 0) sx = 1;
            if (sy <= 0) sy = 1;

            return new Rect(r.X / sx, r.Y / sy, r.Width / sx, r.Height / sy);
        }
    }
}
