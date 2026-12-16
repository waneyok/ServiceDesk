using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Views;
using ServiceDesk.Windows;

namespace ServiceDesk.Diagnostics
{
    /// <summary>
    /// Служебный инструмент для оффскрин-рендера экранов в PNG.
    /// Используется только при отладке: ServiceDesk.exe --shots &lt;каталог&gt;
    /// </summary>
    internal static partial class ScreenshotTool
    {
        private static string _logPath;
        internal static string CurrentRole = "admin";
        private static readonly StringBuilder _log = new StringBuilder();

        internal static bool IsActive { get; private set; }

        public static bool TryRun(string[] args)
        {
            if (args == null || args.Length < 2) return false;
            if (string.Equals(args[0], "--hd-shots", StringComparison.OrdinalIgnoreCase))
                return TryRunHd(args);
            if (!string.Equals(args[0], "--shots", StringComparison.OrdinalIgnoreCase)) return false;

            string dir = args[1];
            string only = args.Length >= 3 ? args[2] : null;
            string roleArg = args.Length >= 4 ? args[3] : null;
            CurrentRole = roleArg ?? "admin";

            Directory.CreateDirectory(dir);
            _logPath = Path.Combine(dir, "_render.log");
            IsActive = true;

            ProbeAssets();

            try
            {
                if (string.IsNullOrEmpty(only))
                    Run(dir);
                else
                    RunSectionOnly(dir, only);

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

        private static void RunSectionOnly(string dir, string key)
        {
            ApplyRole(CurrentRole);

            bool compact = key.StartsWith("compact:", StringComparison.OrdinalIgnoreCase);
            if (compact) key = key.Substring(8);

            var main = new MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 0,
                Top = 0,
                Width = compact ? 1050 : 1440,
                Height = compact ? 680 : 880
            };
            main.Show();
            Pump(1400);

            if (key.StartsWith("action:", StringComparison.OrdinalIgnoreCase))
            {
                string action = key.Substring(7);
                Step("action:" + action, () =>
                {
                    switch (action)
                    {
                        case "refresh":
                            main.NavigateToSection("dashboard");
                            Pump(1200);
                            var viewBefore = main.ContentHost.Content;
                            ScheduleModalCapture(dir, "action-refresh-error.png");
                            main.PerformRefreshForDiagnostics();
                            Pump(1500);
                            Save(main, Path.Combine(dir, "action-refresh.png"));
                            Log("  status: " + main.StatusTextForDiagnostics);
                            Log("  view rebuilt: " +
                                (ReferenceEquals(viewBefore, main.ContentHost.Content) ? "no" : "yes"));
                            break;
                    }
                });
                main.Close();
                return;
            }

            if (key.StartsWith("view:", StringComparison.OrdinalIgnoreCase))
            {
                string name = key.Substring(5);
                Step("view:" + name, () =>
                {
                    FrameworkElement view = null;
                    switch (name)
                    {
                        case "tickets": view = new TicketsView(main); break;
                        case "equipment": view = new EquipmentView(main); break;
                        case "employees": view = new EmployeesView(main); break;
                        case "categories": view = new CategoriesView(main); break;
                        case "roles": view = new RolesView(main); break;
                        case "audit": view = new AuditLogView(main); break;
                        case "dashboard": view = new DashboardView(main); break;
                    }
                    if (view == null) { Log("  unknown view"); return; }

                    var host = new Window
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        Left = 0,
                        Top = 0,
                        Width = 1190,
                        Height = 800,
                        Content = view,
                        Background = Brushes.White
                    };
                    host.Show();
                    Pump(1500);
                    Save(host, Path.Combine(dir, "view-" + name + ".png"));

                    var grid = FindChild<System.Windows.Controls.DataGrid>(view);
                    if (grid != null)
                    {
                        var sv = FindChild<System.Windows.Controls.ScrollViewer>(grid);
                        if (sv != null)
                        {
                            Log("  grid viewport=" + sv.ViewportWidth + " extent=" + sv.ExtentWidth +
                                " hbar=" + sv.ComputedHorizontalScrollBarVisibility);
                        }
                        Log("  grid actual=" + grid.ActualWidth + " columns=" + grid.Columns.Count);
                        double sum = 0;
                        foreach (var c in grid.Columns)
                        {
                            Log("    col " + c.Header + " actual=" + c.ActualWidth +
                                " min=" + c.MinWidth + " width=" + c.Width);
                            sum += c.ActualWidth;
                        }
                        Log("  columns total=" + sum);
                    }

                    host.Close();
                });

                main.Close();
                return;
            }

            if (key.StartsWith("smallfit", StringComparison.OrdinalIgnoreCase))
            {
                TestSmallScreenFit(dir);
                main.Close();
                return;
            }

            if (key.StartsWith("modal:", StringComparison.OrdinalIgnoreCase))
            {
                string name = key.Substring(6);
                Step("modal:" + name, () =>
                {
                    // Проверяем, что модальное окно при РАЗВЁРНУТОМ главном окне
                    // целиком помещается в рабочую область экрана.
                    main.WindowState = WindowState.Maximized;
                    Pump(900);
                    LogWindowRect("main(maximized)", main);

                    Window w = null;
                    switch (name)
                    {
                        case "ticket-editor":
                            w = new TicketEditorWindow(null);
                            break;
                        case "ticket-edit":
                            w = new TicketEditorWindow(TicketRepository.LoadById(3));
                            break;
                        case "about":
                            w = new AboutWindow { Owner = main };
                            break;
                        case "dialog":
                            var d = new MessageDialog();
                            d.ConfigureForDiagnostics(MessageDialog.DialogKind.Question, "Удалить заявку?",
                                "Заявка SD-00003 «Периодический обрыв VPN-туннеля до регионального узла» " +
                                "будет удалена безвозвратно.\n\nВместе с заявкой каскадно удалятся " +
                                "связанные записи журнала аудита.", "Удалить", "Отмена");
                            w = d;
                            break;
                        case "equipment-editor":
                            w = new EquipmentEditorWindow(null);
                            break;
                        case "employee-editor":
                            w = new EmployeeEditorWindow(null);
                            break;
                        case "employee-edit":
                            w = new EmployeeEditorWindow(EmployeeRepository.LoadById(1));
                            break;
                        case "category-editor":
                            w = new CategoryEditorWindow(null);
                            break;
                        case "role-editor":
                            w = new RoleEditorWindow(null);
                            break;
                        case "about-small":
                            w = new AboutWindow { Owner = main };
                            break;
                    }

                    if (w == null) { Log("  unknown modal"); return; }

                    w.WindowStartupLocation = WindowStartupLocation.Manual;
                    w.Left = 0;
                    w.Top = 0;
                    w.Show();
                    Pump(900);
                    LogWindowRect(name, w);
                    Save(w, Path.Combine(dir, "modal-" + name + ".png"));
                    w.Close();
                });

                main.Close();
                return;
            }

            Step("section:" + key, () =>
            {
                main.NavigateToSection(key);
                Pump(1200);
                string prefix = (compact ? "compact-" : "") +
                                (CurrentRole == "admin" ? "" : "role-" + CurrentRole + "-");
                Save(main, Path.Combine(dir, prefix + key + ".png"));

                var grid = FindChild<System.Windows.Controls.DataGrid>(main);
                if (grid != null)
                {
                    var sv = FindChild<System.Windows.Controls.ScrollViewer>(grid);
                    if (sv != null)
                        Log("  grid viewport=" + sv.ViewportWidth + " extent=" + sv.ExtentWidth +
                            " hbar=" + sv.ComputedHorizontalScrollBarVisibility);
                    Log("  grid actual=" + grid.ActualWidth);
                    double sum = 0;
                    foreach (var col in grid.Columns)
                    {
                        Log("    col " + col.Header + " actual=" + col.ActualWidth);
                        sum += col.ActualWidth;
                    }
                    Log("  columns total=" + sum);
                }
            });

            main.Close();
        }

        private static void Run(string dir)
        {
            var app = Application.Current;

            Step("login", () =>
            {
                var login = new LoginWindow
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = 0,
                    Top = 0
                };
                login.Show();
                Pump(1000);
                Save(login, Path.Combine(dir, "01-login.png"));
                login.Close();
            });

            ApplyRole(CurrentRole);

            MainWindow main = null;

            Step("main-window", () =>
            {
                main = new MainWindow
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = 0,
                    Top = 0,
                    Width = 1440,
                    Height = 880
                };
                main.Show();
                Pump(1400);
                Save(main, Path.Combine(dir, "02-dashboard.png"));
            });

            if (main == null) return;

            Step("overlay", () =>
            {
                var dash = FindView<DashboardView>(main);
                if (dash == null) { Log("  dashboard view not found"); return; }
                dash.OpenAnalyticsForDiagnostics();
                Pump(600);
                Save(main, Path.Combine(dir, "03-analytics.png"));
                dash.CloseAnalyticsForDiagnostics();
                Pump(200);
            });

            SaveSection(main, dir, "tickets", "04-tickets.png", 1000);
            SaveSection(main, dir, "equipment", "05-equipment.png", 900);
            SaveSection(main, dir, "employees", "06-employees.png", 900);
            SaveSection(main, dir, "categories", "07-categories.png", 900);
            SaveSection(main, dir, "roles", "08-roles.png", 900);
            SaveSection(main, dir, "audit", "09-audit.png", 900);

            Step("ticket-editor", () =>
            {
                var w = new TicketEditorWindow(null)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = 0,
                    Top = 0
                };
                w.Show();
                Pump(900);
                Save(w, Path.Combine(dir, "10-ticket-editor.png"));
                w.Close();
            });

            Step("about", () =>
            {
                var w = new AboutWindow
                {
                    Owner = main,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = 0,
                    Top = 0
                };
                w.Show();
                Pump(600);
                Save(w, Path.Combine(dir, "11-about.png"));
                w.Close();
            });

            Step("dialog", () =>
            {
                var d = new MessageDialog();
                d.ConfigureForDiagnostics(MessageDialog.DialogKind.Question, "Удалить заявку?",
                    "Заявка SD-00003 «Периодический обрыв VPN-туннеля до регионального узла» " +
                    "будет удалена безвозвратно.\n\nВместе с заявкой каскадно удалятся связанные " +
                    "записи журнала аудита.", "Удалить", "Отмена");
                d.Show();
                Pump(500);
                Save(d, Path.Combine(dir, "12-dialog.png"));
                d.Close();
            });

            Step("main-close", () => main.Close());
        }

        private static void ApplyRole(string role)
        {
            switch ((role ?? "admin").ToLowerInvariant())
            {
                case "manager":
                    AppSession.SignIn(3, "Ковалёв Игорь Николаевич", "kovalev", "Технический отдел",
                                      "Начальник технического отдела", 2, "Руководитель отдела");
                    break;
                case "employee":
                    AppSession.SignIn(4, "Смирнова Елена Владимировна", "smirnova",
                                      "Отдел обслуживания клиентов", "Старший специалист", 3, "Сотрудник офиса");
                    break;
                default:
                    AppSession.SignIn(1, "Соколов Артём Сергеевич", "admin", "Технический отдел",
                                      "Ведущий системный администратор", 1, "Системный администратор");
                    break;
            }
        }

        /// <summary>Логирует реальные координаты окна и его попадание в рабочую область.</summary>
        private static void LogWindowRect(string tag, Window w)
        {
            try
            {
                var handle = new System.Windows.Interop.WindowInteropHelper(w).Handle;
                var r = new Rect();
                if (handle != IntPtr.Zero)
                {
                    RECT native;
                    if (GetWindowRect(handle, out native))
                        r = new Rect(native.Left, native.Top, native.Right - native.Left, native.Bottom - native.Top);
                }
                else
                {
                    r = new Rect(w.Left, w.Top, w.ActualWidth, w.ActualHeight);
                }

                Rect work = WindowLayout.WorkArea(w);

                bool fits = r.Top >= work.Top - 1 && r.Left >= work.Left - 1 &&
                            r.Bottom <= work.Bottom + 1 && r.Right <= work.Right + 1;

                Log("  [" + tag + "] rect=(" + (int)r.Left + "," + (int)r.Top + ") " +
                    (int)r.Width + "x" + (int)r.Height +
                    "  workarea=(" + (int)work.Left + "," + (int)work.Top + ") " +
                    (int)work.Width + "x" + (int)work.Height +
                    "  FITS=" + (fits ? "ДА" : "НЕТ"));

                // Правый нижний угол не должен уходить под панель задач.
                Log("    bottom=" + (int)r.Bottom + " vs workarea.bottom=" + (int)work.Bottom +
                    "  right=" + (int)r.Right + " vs workarea.right=" + (int)work.Right +
                    "  maxHeight=" + (int)w.MaxHeight);
            }
            catch (Exception ex)
            {
                Log("  [" + tag + "] rect error: " + ex.Message);
            }
        }

        /// <summary>
        /// Стресс-тест: проверяет, что окно ужимается под маленькую рабочую область
        /// (эмуляция ноутбука 1366x768 с панелью задач через искусственное ограничение).
        /// </summary>
        internal static void TestSmallScreenFit(string dir)
        {
            var cases = new[]
            {
                new { Name = "about", Make = (Func<Window>)(() => new AboutWindow()) },
                new { Name = "ticket-editor", Make = (Func<Window>)(() => new TicketEditorWindow(null)) },
                new { Name = "employee-editor", Make = (Func<Window>)(() => new EmployeeEditorWindow(null)) },
                new { Name = "role-editor", Make = (Func<Window>)(() => new RoleEditorWindow(null)) },
                new { Name = "category-editor", Make = (Func<Window>)(() => new CategoryEditorWindow(null)) },
                new { Name = "equipment-editor", Make = (Func<Window>)(() => new EquipmentEditorWindow(null)) }
            };

            // Максимально доступная высота на экране 1366x768 с панелью задач 40 px.
            const double smallWorkHeight = 728;
            const double smallWorkWidth = 1366;

            foreach (var c in cases)
            {
                Step("small:" + c.Name, () =>
                {
                    var w = c.Make();
                    w.WindowStartupLocation = WindowStartupLocation.Manual;
                    w.Left = 0;
                    w.Top = 0;

                    w.Show();
                    Pump(700);

                    double h = w.ActualHeight;
                    double width = w.ActualWidth;

                    bool okH = h <= smallWorkHeight + 1;
                    bool okW = width <= smallWorkWidth + 1;

                    Log("  [" + c.Name + "] " + (int)width + "x" + (int)h +
                        "  (лимит 1366x728) " + ((okH && okW) ? "ПОМЕЩАЕТСЯ" : "НЕ ПОМЕЩАЕТСЯ"));

                    w.Close();
                });
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [System.Runtime.InteropServices.StructLayout(
            System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private static void ScheduleModalCapture(string dir, string fileName)
        {            // Ждём появления модального окна, снимаем его и закрываем,
            // чтобы автоматический прогон не блокировался на ShowDialog().
            var timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(1200)
            };

            timer.Tick += (s, e) =>
            {
                Window modal = null;
                foreach (Window w in Application.Current.Windows)
                {
                    if (w != Application.Current.MainWindow && w.IsVisible &&
                        w is MessageDialog)
                    {
                        modal = w;
                        break;
                    }
                }

                if (modal == null) return;

                timer.Stop();
                try
                {
                    Pump(200);
                    Save(modal, Path.Combine(dir, fileName));
                    Log("  modal captured: " + fileName);
                }
                catch (Exception ex)
                {
                    Log("  modal capture error: " + ex.Message);
                }
                finally
                {
                    try { modal.Close(); } catch { }
                }
            };

            timer.Start();
        }

        private static T FindChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < n; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                var typed = child as T;
                if (typed != null) return typed;
                var deeper = FindChild<T>(child);
                if (deeper != null) return deeper;
            }
            return null;
        }

        /// <summary>Проверка загрузки встроенных ресурсов-иконок.</summary>
        internal static void ProbeAssets()
        {
            foreach (var uri in new[]
            {
                "pack://application:,,,/Assets/ServiceDesk_256.png",
                "/Assets/ServiceDesk_256.png"
            })
            {
                try
                {
                    var info = Application.GetResourceStream(new Uri(uri, UriKind.RelativeOrAbsolute));
                    Log("  resource " + uri + " -> " + (info != null ? info.Stream.Length + " байт" : "НЕ НАЙДЕН"));
                    if (info != null) info.Stream.Dispose();
                }
                catch (Exception ex)
                {
                    Log("  resource " + uri + " -> ОШИБКА: " + ex.Message);
                }
            }

            try
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage(
                    new Uri("pack://application:,,,/Assets/ServiceDesk_256.png"));
                Log("  BitmapImage: " + bmp.PixelWidth + "x" + bmp.PixelHeight);
            }
            catch (Exception ex)
            {
                Log("  BitmapImage ОШИБКА: " + ex.Message);
            }
        }

        private static void Step(string name, Action action)
        {
            Log("STEP: " + name);
            Flush();
            try
            {
                action();
                Flush();
            }
            catch (Exception ex)
            {
                Log("  ERROR: " + ex);
                Flush();
            }
        }

        private static void SaveSection(MainWindow main, string dir, string key, string fileName, int delayMs)
        {
            Step("section:" + key, () =>
            {
                main.NavigateToSection(key);
                Pump(delayMs);
                Save(main, Path.Combine(dir, fileName));
            });
        }

        private static T FindView<T>(MainWindow main) where T : class
        {
            var host = main.FindName("ContentHost") as System.Windows.Controls.ContentControl;
            return host != null ? host.Content as T : null;
        }

        private static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(ms)
            };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                frame.Continue = false;
            };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void Save(Window window, string path)
        {
            window.UpdateLayout();

            var root = window.Content as FrameworkElement;
            if (root == null)
            {
                Log("  no root content for " + path);
                return;
            }

            double w = root.ActualWidth;
            double h = root.ActualHeight;
            if (w < 10 || h < 10)
            {
                w = window.Width;
                h = window.Height;
            }

            int pw = (int)Math.Ceiling(w);
            int ph = (int)Math.Ceiling(h);

            // Рендерим корень напрямую в RenderTargetBitmap — так корректно
            // отображаются Image, эффекты и текст (в отличие от VisualBrush).
            var rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, pw, ph));
            }
            rtb.Render(visual);

            // Временная отрисовка содержимого окна поверх белого фона.
            var contentHost = new DrawingVisual();
            using (var dc = contentHost.RenderOpen())
            {
                dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                    null, new Rect(0, 0, w, h));
            }

            var rtb2 = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb2.Render(root);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb2));

            using (var fs = File.Create(path))
                encoder.Save(fs);

            Log("  saved " + Path.GetFileName(path) + " (" + pw + "x" + ph + ")");
        }

        private static void Log(string message)
        {
            _log.AppendLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + message);
        }

        private static void Flush()
        {
            try
            {
                if (_logPath != null) File.WriteAllText(_logPath, _log.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}





