using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;
using ServiceDesk.Views;
using ServiceDesk.Windows;
using ServiceDeskWindow = System.Windows.Window;

namespace ServiceDesk.Diagnostics
{
    /// <summary>
    /// Служебный оффскрин-рендер экранов в HD (1920x1080 PNG).
    /// Запуск (только Debug-сборка):
    ///   ServiceDesk.exe --hd-shots &lt;каталог&gt; [секция] [роль]
    /// Окна создаются по-настоящему, но показываются неактивированными и за пределами
    /// экрана; затем визуальное дерево отвязывается от HWND, укладывается в логический
    /// холст 1600x900 DIP и рендерится в 1920x1080 пикселей (DPI 115.2 = 1920/1600),
    /// поэтому текст растеризуется заново и остаётся чётким.
    /// Существующие режимы --shots и --selftest не затрагиваются.
    /// </summary>
    internal static partial class ScreenshotTool
    {
        private const double HdWidth = 1600;        // DIP логического холста
        private const double HdHeight = 900;
        private const double HdDpi = 115.2;         // 1920 / 1600 -> ровно 1920x1080 px
        private const int HdPixelWidth = 1920;
        private const int HdPixelHeight = 1080;
        private const int Offscreen = -30000;       // далеко за пределами любого монитора

        /// <summary>Точка входа режима --hd-shots.</summary>
        internal static bool TryRunHd(string[] args)
        {
            if (args == null || args.Length < 2) return false;
            if (!string.Equals(args[0], "--hd-shots", StringComparison.OrdinalIgnoreCase)) return false;

            string dir = args[1];
            string only = args.Length >= 3 ? args[2] : null;
            string roleArg = args.Length >= 4 ? args[3] : null;
            CurrentRole = roleArg ?? "admin";

            Directory.CreateDirectory(dir);
            _logPath = Path.Combine(dir, "_render-hd.log");
            IsActive = true;

            try
            {
                RunHdShots(dir, only);
                Log("OK");
            }
            catch (Exception ex)
            {
                Log("FATAL: " + ex);
            }

            Flush();
            Application.Current.Shutdown();
            return true;
        }

        private static void RunHdShots(string dir, string only)
        {
            string key = string.IsNullOrEmpty(only) ? "all" : only.ToLowerInvariant();
            bool all = key == "all" || key == "*";

            // ===================== ЭКРАН ВХОДА =====================
            if (all || key == "login")
            {
                Step("hd:login", () =>
                {
                    var login = new LoginWindow();
                    CaptureHdWindow(login, Path.Combine(dir, "login.png"), "login",
                        HdCaptureMode.CenterCard, BackgroundCadet.Dark);
                });
            }

            // Роль должна быть выставлена ДО создания MainWindow:
            // от неё зависят состав навигации и права разделов.
            ApplyRole(CurrentRole);

            var main = new MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = Offscreen,
                Top = Offscreen,
                Width = 1366,
                Height = 768
            };

            Step("hd:main-show", () =>
            {
                GuardOffscreen(main);
                main.Show();
                Pump(1500);
                ForceOffscreen(main);
                Pump(150);
                Log("  main window realized: " + main.ActualWidth + "x" + main.ActualHeight);
            });

            // ---- 1. Дашборд ----
            if (all || key == "dashboard")
            {
                Step("hd:dashboard", () =>
                {
                    main.NavigateToSection("dashboard");
                    Pump(1400);
                    CaptureHdWindow(main, Path.Combine(dir, "dashboard.png"), "dashboard",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark);
                });
            }

            // ---- 2. Расширенная аналитика (реальный OpenAnalyticsForDiagnostics) ----
            if (all || key == "analytics")
            {
                Step("hd:analytics", () =>
                {
                    main.NavigateToSection("dashboard");
                    Pump(1000);
                    CaptureHdWindow(main, Path.Combine(dir, "dashboard-analytics.png"), "dashboard-analytics",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark,
                        apply: () =>
                        {
                            var dash = main.ContentHost.Content as DashboardView;
                            if (dash == null) { Log("  dashboard view not found"); return; }
                            dash.OpenAnalyticsForDiagnostics();
                            Pump(800);
                        },
                        after: () =>
                        {
                            var dash = main.ContentHost.Content as DashboardView;
                            if (dash != null) dash.CloseAnalyticsForDiagnostics();
                            Pump(150);
                        });
                });
            }

            // ---- 3. Заявки ----
            if (all || key == "tickets")
            {
                Step("hd:tickets", () =>
                {
                    main.NavigateToSection("tickets");
                    Pump(1400);
                    CaptureHdWindow(main, Path.Combine(dir, "tickets.png"), "tickets",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark);
                });
            }

            // ---- 4. Заявки с реальным фильтром «Только просроченные» ----
            if (all || key == "tickets-filtered")
            {
                Step("hd:tickets-filtered", () =>
                {
                    main.NavigateToSection("tickets");
                    Pump(1200);
                    CaptureHdWindow(main, Path.Combine(dir, "tickets-filtered.png"), "tickets-filtered",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark,
                        apply: () =>
                        {
                            var view = main.ContentHost.Content as TicketsView;
                            if (view == null) { Log("  TicketsView not active"); return; }
                            var chk = view.FindName("ChkOverdue") as CheckBox;
                            if (chk == null) { Log("  ChkOverdue not found"); return; }
                            chk.IsChecked = true;   // Checked -> OnFilterChanged -> ApplyFilters
                            Pump(600);
                            var count = view.FindName("CountLabel") as TextBlock;
                            Log("  filter result: " + (count != null ? count.Text : "?"));
                        });
                });
            }

            // ---- 6. Оборудование ----
            if (all || key == "equipment")
            {
                Step("hd:equipment", () =>
                {
                    main.NavigateToSection("equipment");
                    Pump(1200);
                    CaptureHdWindow(main, Path.Combine(dir, "equipment.png"), "equipment",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark);
                });
            }

            // ---- 7. Сотрудники ----
            if (all || key == "employees")
            {
                Step("hd:employees", () =>
                {
                    main.NavigateToSection("employees");
                    Pump(1200);
                    CaptureHdWindow(main, Path.Combine(dir, "employees.png"), "employees",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark);
                });
            }

            // ---- 12. Сотрудники в компактном режиме бокового меню (реальный обработчик) ----
            if (all || key == "employees-compact")
            {
                Step("hd:employees-compact", () =>
                {
                    main.NavigateToSection("employees");
                    Pump(1100);
                    CaptureHdWindow(main, Path.Combine(dir, "employees-compact.png"), "employees-compact",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark,
                        apply: () =>
                        {
                            // Тот же обработчик, что у кнопки «Свернуть боковое меню».
                            InvokePrivate(main, "OnToggleSidebarClick", main, new RoutedEventArgs());
                            Pump(700);
                            Log("  sidebar collapsed=" + main.IsSidebarCollapsed);
                        },
                        after: () =>
                        {
                            InvokePrivate(main, "OnToggleSidebarClick", main, new RoutedEventArgs());
                            Pump(500);
                        });
                });
            }

            // ---- 8. Журнал аудита ----
            if (all || key == "audit")
            {
                Step("hd:audit", () =>
                {
                    main.NavigateToSection("audit");
                    Pump(1200);
                    CaptureHdWindow(main, Path.Combine(dir, "audit.png"), "audit",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark);
                });
            }

            // ---- 10. Командная палитра (реальный MainWindow.OpenCommandPalette) ----
            if (all || key == "palette")
            {
                Step("hd:palette", () =>
                {
                    main.NavigateToSection("dashboard");
                    Pump(1100);
                    CaptureHdWindow(main, Path.Combine(dir, "command-palette.png"), "command-palette",
                        HdCaptureMode.FillWindow, BackgroundCadet.Dark,
                        apply: () =>
                        {
                            InvokePrivate(main, "OpenCommandPalette");
                            Pump(600);
                            var list = main.FindName("CommandListBox") as ListBox;
                            Log("  palette items: " + (list != null ? list.Items.Count.ToString() : "?"));
                        },
                        after: () => { InvokePrivate(main, "CloseCommandPalette"); Pump(150); });
                });
            }

            // ---- 11. Светлая тема (реальное переключение ThemeManager) ----
            if (all || key == "light")
            {
                Step("hd:light", () =>
                {
                    main.NavigateToSection("dashboard");
                    Pump(1100);
                    CaptureHdWindow(main, Path.Combine(dir, "theme-light.png"), "theme-light",
                        HdCaptureMode.FillWindow, BackgroundCadet.Light,
                        apply: () =>
                        {
                            // Ровно тот же путь, что у кнопки темы в шапке окна.
                            InvokePrivate(main, "OnToggleThemeClick", main, new RoutedEventArgs());
                            Pump(1000);
                            Log("  theme now: " + (ThemeManager.IsDark ? "dark" : "light"));
                        },
                        after: () =>
                        {
                            InvokePrivate(main, "OnToggleThemeClick", main, new RoutedEventArgs());
                            Pump(600);
                            Log("  theme restored: " + (ThemeManager.IsDark ? "dark" : "light"));
                        });
                });
            }

            // ---- 5. Редактор заявки (реальный TicketEditorWindow с LoadById(3)) ----
            if (all || key == "ticket-editor")
            {
                Step("hd:ticket-editor", () =>
                {
                    TicketRow row = null;
                    try { row = TicketRepository.LoadById(3); }
                    catch (Exception ex) { Log("  LoadById(3) failed: " + ex.Message); }

                    if (row == null) { Log("  ticket 3 not found — editor skipped"); return; }

                    var editor = new TicketEditorWindow(row);
                    CaptureHdWindow(editor, Path.Combine(dir, "ticket-editor.png"), "ticket-editor",
                        HdCaptureMode.CenterCard, BackgroundCadet.Dark);
                });
            }

            Step("hd:main-close", () => { try { main.Close(); } catch { } });
        }

        // ===================== ВИДЫ ЗАХВАТА =====================

        private enum HdCaptureMode
        {
            /// <summary>Контент растягивается на весь холст 1600x900 (основное окно).</summary>
            FillWindow,
            /// <summary>Контент сохраняет свой натуральный размер и центрируется (карточки-диалоги).</summary>
            CenterCard
        }

        private enum BackgroundCadet
        {
            Dark,
            Light
        }

        // ===================== ОФФСКРИН-ГАРАНТИИ =====================

        /// <summary>
        /// Окна приложения при Loaded сами возвращаются в рабочую область (WindowLayout).
        /// Подписываемся ПОСЛЕ конструктора, поэтому наш обработчик выполняется последним
        /// и уводит окно обратно за пределы экрана до первого кадра отрисовки.
        /// </summary>
        private static void GuardOffscreen(ServiceDeskWindow window)
        {
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = Offscreen;
            window.Top = Offscreen;

            window.Loaded += (s, e) =>
            {
                window.Left = Offscreen;
                window.Top = Offscreen;
            };
        }

        private static void ForceOffscreen(ServiceDeskWindow window)
        {
            try
            {
                if (window.Left != Offscreen) window.Left = Offscreen;
                if (window.Top != Offscreen) window.Top = Offscreen;
            }
            catch { }
        }

        // ===================== РЕАЛЬНЫЕ ДЕЙСТВИЯ =====================

        private static void InvokePrivate(object target, string method, params object[] args)
        {
            var mi = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) { Log("  method " + method + " not found"); return; }
            try { mi.Invoke(target, args); }
            catch (Exception ex) { Log("  invoke " + method + " error: " + ex.Message); }
        }

        // ===================== ОТВЯЗКА + РЕНДЕР =====================

        private static void CaptureHdWindow(ServiceDeskWindow window, string path, string tag,
            HdCaptureMode mode, BackgroundCadet background,
            Action apply = null, Action after = null)
        {
            GuardOffscreen(window);
            if (!window.IsVisible) window.Show();
            Pump(800);
            ForceOffscreen(window);

            try { apply?.Invoke(); }
            catch (Exception ex) { Log("  apply error: " + ex.Message); }

            window.UpdateLayout();
            Pump(250);

            var fe = window.Content as FrameworkElement;
            if (fe == null)
            {
                Log("  no root content for " + path);
                return;
            }

            // Натуральный размер карточки запоминаем ДО отвязки от окна.
            double naturalW = fe.ActualWidth > 10 ? fe.ActualWidth : window.Width;
            double naturalH = fe.ActualHeight > 10 ? fe.ActualHeight : window.Height;

            // Отвязываем содержимое от HWND. Окно не закрываем — чтобы не разрушить
            // визуальное дерево и подписки, — а просто прячем.
            window.Content = null;

            var canvas = new Border
            {
                Width = HdWidth,
                Height = HdHeight,
                Background = background == BackgroundCadet.Light
                    ? new SolidColorBrush(Color.FromRgb(0xED, 0xEE, 0xF0))
                    : new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x14))
            };

            if (mode == HdCaptureMode.FillWindow)
            {
                canvas.Child = fe;                 // растягивается на 1600x900
            }
            else
            {
                fe.Width = naturalW;
                fe.Height = naturalH;
                fe.HorizontalAlignment = HorizontalAlignment.Center;
                fe.VerticalAlignment = VerticalAlignment.Center;
                fe.Margin = new Thickness(0);

                var centre = new Grid();
                centre.Children.Add(fe);
                canvas.Child = centre;
            }

            canvas.Measure(new Size(HdWidth, HdHeight));
            canvas.Arrange(new Rect(0, 0, HdWidth, HdHeight));
            canvas.UpdateLayout();

            // Даём отложенным биндингам/виртуализации списков завершиться.
            Pump(350);
            canvas.UpdateLayout();

            try
            {
                RenderHd(canvas, path);
                Log("  [" + tag + "] natural=" + Math.Round(naturalW) + "x" + Math.Round(naturalH) +
                    " mode=" + mode);
                LogGridInfo(fe, tag);
            }
            catch (Exception ex)
            {
                Log("  render error: " + ex);
            }

            try { after?.Invoke(); }
            catch (Exception ex) { Log("  after error: " + ex.Message); }

            // Возвращаем содержимое в окно, чтобы его можно было корректно закрыть.
            try
            {
                canvas.Child = null;
                fe.Width = double.NaN;
                fe.Height = double.NaN;
                fe.HorizontalAlignment = HorizontalAlignment.Stretch;
                fe.VerticalAlignment = VerticalAlignment.Stretch;
                window.Content = fe;
                window.UpdateLayout();
            }
            catch { }

            try { if (window.IsVisible) window.Hide(); } catch { }
        }

        /// <summary>Рендер готового визуала в 1920x1080 PNG (DPI 115.2 → чёткий текст).</summary>
        private static void RenderHd(FrameworkElement root, string path)
        {
            var rtb = new RenderTargetBitmap(HdPixelWidth, HdPixelHeight, HdDpi, HdDpi, PixelFormats.Pbgra32);
            rtb.Render(root);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));

            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            using (var fs = File.Create(full))
                encoder.Save(fs);

            Log("  saved " + Path.GetFileName(full) + " (" + HdPixelWidth + "x" + HdPixelHeight + ")");
        }

        // ===================== ДИАГНОСТИКА ВЁРСТКИ =====================

        private static void LogGridInfo(DependencyObject root, string tag)
        {
            var grid = FindChild<DataGrid>(root);
            if (grid == null) return;

            var sv = FindChild<ScrollViewer>(grid);
            Log("  [" + tag + "] dataGrid=" + Math.Round(grid.ActualWidth) + "x" + Math.Round(grid.ActualHeight) +
                (sv != null
                    ? " viewport=" + Math.Round(sv.ViewportWidth) + "x" + Math.Round(sv.ViewportHeight) +
                      " extent=" + Math.Round(sv.ExtentWidth) + "x" + Math.Round(sv.ExtentHeight)
                    : "") +
                " rows=" + (grid.Items != null ? grid.Items.Count : 0));
        }
    }
}