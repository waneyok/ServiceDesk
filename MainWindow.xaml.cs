using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Navigation;
using ServiceDesk.Views;
using ServiceDesk.Windows;

namespace ServiceDesk
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<NavItem> _navItems = new ObservableCollection<NavItem>();
        private readonly Dictionary<string, FrameworkElement> _viewCache = new Dictionary<string, FrameworkElement>();
        private readonly DispatcherTimer _clockTimer;
        private readonly DispatcherTimer _toastTimer;

        private string _activeKey;
        private bool _isBusy;

        public static readonly DependencyProperty IsSidebarCollapsedProperty =
            DependencyProperty.Register(nameof(IsSidebarCollapsed), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

        public bool IsSidebarCollapsed
        {
            get => (bool)GetValue(IsSidebarCollapsedProperty);
            set => SetValue(IsSidebarCollapsedProperty, value);
        }

        public MainWindow()
        {
            InitializeComponent();

            NavList.ItemsSource = _navItems;
            BuildNavigation();
            ApplyUserInfo();

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            _clockTimer.Tick += (s, e) => UpdateClock();
            _clockTimer.Start();

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); HideToast(); };

            Loaded += OnLoaded;
            PreviewKeyDown += OnPreviewKeyDown;
            StateChanged += OnStateChanged;
            MouseLeftButtonDown += OnChromeDrag;
        }

        /// <summary>Перетаскивание окна за верхнюю панель (окно без системного заголовка).</summary>
        private void OnChromeDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            if (e.ClickCount == 2)
            {
                OnMaximizeClick(sender, null);
                return;
            }

            try { DragMove(); } catch { /* перетаскивание прервано */ }
        }

        // =============================== ИНИЦИАЛИЗАЦИЯ ===============================

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            UpdateClock();
            UpdateStatusBar();
            NavigateTo("dashboard");

            // Окно не должно выходить за рабочую область экрана
            // (защита от панели задач и неверного масштаба DPI).
            WindowLayout.Apply(this, 0);
        }

        private void BuildNavigation()
        {
            _navItems.Clear();

            _navItems.Add(new NavItem
            {
                Key = "dashboard", Title = "Главная", IconKey = "I.Dashboard", IsVisible = true
            });
            _navItems.Add(new NavItem
            {
                Key = "tickets", Title = "Заявки", IconKey = "I.Ticket", IsVisible = true
            });
            _navItems.Add(new NavItem
            {
                Key = "equipment", Title = "Оборудование", IconKey = "I.Equipment", IsVisible = true
            });
            _navItems.Add(new NavItem
            {
                Key = "employees", Title = "Сотрудники", IconKey = "I.Employees",
                IsVisible = AppSession.CanViewEmployees
            });
            _navItems.Add(new NavItem
            {
                Key = "categories", Title = "Категории заявок", IconKey = "I.Category",
                IsVisible = AppSession.CanViewCategories
            });
            _navItems.Add(new NavItem
            {
                Key = "roles", Title = "Роли доступа", IconKey = "I.Roles",
                IsVisible = AppSession.CanViewRoles
            });
            _navItems.Add(new NavItem
            {
                Key = "audit", Title = "Журнал аудита", IconKey = "I.Audit",
                IsVisible = AppSession.CanViewAudit
            });
        }

        private void ApplyUserInfo()
        {
            AvatarText.Text = AppSession.Initials;
            TopAvatarText.Text = AppSession.Initials;
            UserNameText.Text = AppSession.FullName ?? "—";
            UserRoleText.Text = AppSession.RoleName ?? "—";
            TopUserName.Text = AppSession.FullName ?? "—";
            TopUserRole.Text = AppSession.RoleName ?? "—";
            Title = "ИС «ServiceDesk» — АРМ системного администратора · " + (AppSession.FullName ?? "");
        }

        // =============================== НАВИГАЦИЯ ===============================

        private void OnNavClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as System.Windows.Controls.Button;
            if (btn == null || btn.Tag == null) return;
            NavigateTo(btn.Tag.ToString());
        }

        private void NavigateTo(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_activeKey == key) return;

            FrameworkElement view;
            if (!_viewCache.TryGetValue(key, out view))
            {
                view = CreateView(key);
                if (view == null) return;
                _viewCache[key] = view;
            }

            foreach (var item in _navItems)
                item.IsSelected = item.Key == key;

            _activeKey = key;
            ContentHost.Content = view;

            SetHeader(key);
            UpdateStatusBar();

            var refreshable = view as IRefreshableView;
            if (refreshable != null && refreshable.NeedsRefresh)
            {
                SafeRun(() => refreshable.Reload(), "Не удалось загрузить данные раздела");
                refreshable.NeedsRefresh = false;
            }
        }

        private FrameworkElement CreateView(string key)
        {
            switch (key)
            {
                case "dashboard": return new DashboardView(this);
                case "tickets": return new TicketsView(this);
                case "equipment": return new EquipmentView(this);
                case "employees":
                    if (!AppSession.CanViewEmployees) { Deny(); return null; }
                    return new EmployeesView(this);
                case "categories":
                    if (!AppSession.CanViewCategories) { Deny(); return null; }
                    return new CategoriesView(this);
                case "roles":
                    if (!AppSession.CanViewRoles) { Deny(); return null; }
                    return new RolesView(this);
                case "audit":
                    if (!AppSession.CanViewAudit) { Deny(); return null; }
                    return new AuditLogView(this);
            }
            return null;
        }

        private void Deny()
        {
            MessageDialog.ShowWarning(this, "Доступ ограничен",
                "Ваша роль не предусматривает доступ к этому разделу.");
        }

        private void SetHeader(string key)
        {
            switch (key)
            {
                case "dashboard":
                    PageTitleText.Text = "Главная";
                    PageSubtitleText.Text = "Сводная статистика по заявкам, инвентарю и SLA";
                    break;
                case "tickets":
                    PageTitleText.Text = "Заявки";
                    PageSubtitleText.Text = AppSession.CanViewAllTickets
                        ? "Все обращения технической поддержки (vw_TicketsFull)"
                        : "Мои обращения в техническую поддержку";
                    break;
                case "equipment":
                    PageTitleText.Text = "Оборудование";
                    PageSubtitleText.Text = AppSession.CanManageEquipment
                        ? "Инвентарный учёт техники и оргтехники"
                        : "Закреплённое за вами оборудование";
                    break;
                case "employees":
                    PageTitleText.Text = "Сотрудники";
                    PageSubtitleText.Text = "Учётные записи, роли и статус доступа";
                    break;
                case "categories":
                    PageTitleText.Text = "Категории заявок";
                    PageSubtitleText.Text = "Справочник обращений и нормативы SLA";
                    break;
                case "roles":
                    PageTitleText.Text = "Роли доступа";
                    PageSubtitleText.Text = "Справочник ролей и прав пользователей";
                    break;
                case "audit":
                    PageTitleText.Text = "Журнал аудита";
                    PageSubtitleText.Text = "История изменений заявок, зафиксированная триггерами БД";
                    break;
            }
        }

        // =============================== ОБНОВЛЕНИЕ (F5) ===============================

        private void OnToggleThemeClick(object sender, RoutedEventArgs e)
        {
            ThemeManager.Toggle();
            if (ThemeButtonText != null)
                ThemeButtonText.Text = ThemeManager.IsDark ? "Тёмная тема" : "Светлая тема";

            var current = _activeKey;
            _viewCache.Clear();
            _activeKey = null;
            if (!string.IsNullOrEmpty(current))
                NavigateTo(current);
        }

        private void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            PerformFullRefresh();
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F5)
            {
                e.Handled = true;
                PerformFullRefresh();
            }
            else if (e.Key == Key.K && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                e.Handled = true;
                if (CommandPaletteOverlay.Visibility == Visibility.Visible)
                    CloseCommandPalette();
                else
                    OpenCommandPalette();
            }
            else if (e.Key == Key.Escape && CommandPaletteOverlay.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                CloseCommandPalette();
            }
        }

        /// <summary>
        /// Полное обновление без перекомпиляции и перезапуска:
        /// перечитывает App.config с диска, пересоздаёт подключение,
        /// перезагружает активный раздел и обновляет индикатор сервера.
        /// </summary>
        private void PerformFullRefresh()
        {
            if (_isBusy) return;

            AnimateRefreshIcon();
            SetBusy(true, "Перечитывание App.config и переподключение…");

            try
            {
                // 1. Принудительно перечитываем конфигурацию с диска.
                Db.Reload();

                // 2. Проверяем доступность нового сервера.
                string error;
                bool ok = Db.TryTestConnection(out error);

                if (!ok)
                {
                    SetBusy(false);
                    UpdateStatusBar(connected: false);
                    StatusMessage.Text = "Ошибка подключения";

                    MessageDialog.ShowError(this, "Сервер недоступен",
                        "Файл App.config перечитан, но подключиться к новому серверу не удалось.\n\n" +
                        "Сервер: " + Db.ServerName + "\n" +
                        "База данных: " + Db.DatabaseName + "\n\n" +
                        "Причина: " + error + "\n\n" +
                        "Данные на экране оставлены без изменений — они были получены " +
                        "от предыдущего подключения.\n\n" +
                        "Проверьте строку подключения в файле:\n" + Db.ConfigPath);
                    return;
                }

                // 3. Пересоздаём ADO-контекст по свежей строке подключения.
                //    Именно этот шаг обеспечивает «пересоздание подключения/контекста ADO».
                using (var ctx = Db.CreateContext())
                {
                    // Принудительно открываем соединение, чтобы убедиться,
                    // что новый контекст реально работает с новым сервером.
                    var connection = ctx.Database.Connection;
                    connection.Open();
                    connection.Close();
                }

                // 4. Перечитываем данные без пересоздания представлений:
                //    активный раздел — сразу, остальные — при следующем открытии.
                SetBusy(true, "Перезагрузка данных…");

                foreach (var cached in _viewCache)
                {
                    var refreshable = cached.Value as IRefreshableView;
                    if (refreshable == null) continue;

                    if (cached.Key == _activeKey)
                    {
                        SafeRun(() => refreshable.Reload(), "Не удалось обновить данные раздела");
                        refreshable.NeedsRefresh = false;
                    }
                    else
                    {
                        refreshable.NeedsRefresh = true;
                    }
                }

                // 5. Обновляем индикатор сервера/БД.
                UpdateStatusBar();
                StatusMessage.Text = "Обновлено " + DateTime.Now.ToString("HH:mm:ss");

                ShowToast("Данные обновлены",
                    "Подключение пересоздано: " + Db.EndpointDisplay +
                    ". Активный раздел обновлён, остальные — при открытии.", true);
            }
            catch (Exception ex)
            {
                StatusMessage.Text = "Ошибка обновления";
                UpdateStatusBar(connected: false);
                MessageDialog.ShowError(this, "Не удалось обновить",
                    "При перечитывании конфигурации или переподключении возникла ошибка.\n\n" +
                    DbError.Explain(ex) + "\n\nФайл конфигурации:\n" + Db.ConfigPath);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void AnimateRefreshIcon()
        {
            var rotate = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(700))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            var transform = new RotateTransform();
            RefreshIcon.RenderTransform = transform;
            RefreshIcon.RenderTransformOrigin = new Point(0.5, 0.5);
            transform.BeginAnimation(RotateTransform.AngleProperty, rotate);
        }

        // =============================== СЛУЖЕБНОЕ ===============================

        /// <summary>Переход в раздел по ключу (вызывается из дочерних представлений).</summary>
        public void NavigateToSection(string key)
        {
            NavigateTo(key);
        }

        /// <summary>Открыть конкретную заявку в разделе «Заявки».</summary>
        public void OpenTicketFromDashboard(int ticketId)
        {
            NavigateTo("tickets");

            FrameworkElement view;
            if (_viewCache.TryGetValue("tickets", out view))
            {
                var tickets = view as TicketsView;
                if (tickets != null) tickets.SelectTicket(ticketId);
            }
        }

        public void SetBusy(bool busy, string message = null)
        {
            _isBusy = busy;
            LoadingOverlay.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            if (!string.IsNullOrEmpty(message)) LoadingText.Text = message;

            if (busy)
            {
                var rotate = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(900))
                {
                    RepeatBehavior = RepeatBehavior.Forever
                };
                SpinnerTransform.BeginAnimation(RotateTransform.AngleProperty, rotate);
            }
            else
            {
                SpinnerTransform.BeginAnimation(RotateTransform.AngleProperty, null);
            }

            BtnRefresh.IsEnabled = !busy;
            CommandManager.InvalidateRequerySuggested();
        }

        public void UpdateStatusBar(bool connected = true)
        {
            try
            {
                StatusEndpoint.Text = Db.EndpointDisplay + "  ·  " + Db.AuthMode;
                StatusDot.Fill = connected
                    ? (Brush)FindResource("B.Success")
                    : (Brush)FindResource("B.Danger");
            }
            catch
            {
                StatusEndpoint.Text = "—";
            }
        }

        private void UpdateClock()
        {
            var now = DateTime.Now;
            ClockText.Text = now.ToString("HH:mm") + "  ·  " + now.ToString("dd.MM.yyyy");
        }

        public void ShowToast(string title, string body, bool success = true)
        {
            ToastTitle.Text = title;
            ToastBody.Text = body;

            if (success)
            {
                ToastIconBox.Background = (Brush)FindResource("B.SuccessSoft");
                ToastIcon.Stroke = (Brush)FindResource("B.Success");
                ToastIcon.Data = (Geometry)FindResource("I.Check");
            }
            else
            {
                ToastIconBox.Background = (Brush)FindResource("B.DangerSoft");
                ToastIcon.Stroke = (Brush)FindResource("B.Danger");
                ToastIcon.Data = (Geometry)FindResource("I.Warning");
            }

            Toast.Visibility = Visibility.Visible;
            Toast.Opacity = 0;
            var transform = new TranslateTransform(0, -12);
            Toast.RenderTransform = transform;

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
            var slide = new DoubleAnimation(-12, 0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Toast.BeginAnimation(OpacityProperty, fade);
            transform.BeginAnimation(TranslateTransform.YProperty, slide);

            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void HideToast()
        {
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180));
            fade.Completed += (s, e) => Toast.Visibility = Visibility.Collapsed;
            Toast.BeginAnimation(OpacityProperty, fade);
        }

        /// <summary>Безопасный вызов операции БД с показом понятной ошибки.</summary>
        public bool SafeRun(Action action, string errorTitle)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(this, errorTitle, DbError.Explain(ex));
                return false;
            }
        }

        public T SafeLoad<T>(Func<T> loader, string errorTitle, T fallback = default(T))
        {
            try
            {
                return loader();
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(this, errorTitle, DbError.Explain(ex));
                return fallback;
            }
        }

        public void ReloadActiveView()
        {
            if (string.IsNullOrEmpty(_activeKey)) return;
            FrameworkElement view;
            if (!_viewCache.TryGetValue(_activeKey, out view)) return;
            var r = view as IRefreshableView;
            if (r != null) SafeRun(() => r.Reload(), "Не удалось обновить данные");
        }

        /// <summary>Служебный вызов полного обновления для автотеста (F5).</summary>
        internal void PerformRefreshForDiagnostics()
        {
            PerformFullRefresh();
        }

        /// <summary>Текст строки состояния (для автотеста).</summary>
        internal string StatusTextForDiagnostics
        {
            get { return StatusEndpoint.Text + " | " + StatusMessage.Text; }
        }

        // =============================== ОКНО ===============================

        private void OnMinimizeClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void OnMaximizeClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var source = PresentationSource.FromVisual(this) as HwndSource;
            source?.AddHook(WindowProc);
        }

        private static IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0024) // WM_GETMINMAXINFO
            {
                WmGetMinMaxInfo(hwnd, lParam);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private static void WmGetMinMaxInfo(IntPtr hwnd, IntPtr lParam)
        {
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            IntPtr monitor = MonitorFromWindow(hwnd, 0x00000002); // MONITOR_DEFAULTTONEAREST
            if (monitor != IntPtr.Zero)
            {
                var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(monitor, ref monitorInfo))
                {
                    RECT rcWork = monitorInfo.rcWork;
                    RECT rcMonitor = monitorInfo.rcMonitor;
                    mmi.ptMaxPosition.x = Math.Abs(rcWork.left - rcMonitor.left);
                    mmi.ptMaxPosition.y = Math.Abs(rcWork.top - rcMonitor.top);
                    mmi.ptMaxSize.x = Math.Abs(rcWork.right - rcWork.left);
                    mmi.ptMaxSize.y = Math.Abs(rcWork.bottom - rcWork.top);
                }
            }
            Marshal.StructureToPtr(mmi, lParam, true);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private void OnToggleSidebarClick(object sender, RoutedEventArgs e)
        {
            IsSidebarCollapsed = !IsSidebarCollapsed;
            double targetWidth = IsSidebarCollapsed ? 72 : 244;
            var anim = new DoubleAnimation(targetWidth, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            SidebarBorder.BeginAnimation(WidthProperty, anim);
        }

        private void OnStateChanged(object sender, EventArgs e)
        {
            bool maximized = WindowState == WindowState.Maximized;
            MaximizeIcon.Data = (Geometry)FindResource(maximized ? "I.Restore" : "I.Maximize");
            RootBorder.Margin = new Thickness(0);
            var chrome = WindowChrome.GetWindowChrome(this);
            if (chrome != null)
                chrome.ResizeBorderThickness = maximized ? new Thickness(0) : new Thickness(6);
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void OnLogoutClick(object sender, RoutedEventArgs e)
        {
            bool ok = MessageDialog.Confirm(this, "Сменить пользователя",
                "Выйти из текущей учётной записи и вернуться к экрану входа?",
                "Выйти", "Остаться");
            if (!ok) return;

            AppSession.SignOut();
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var login = new LoginWindow();
            bool? result = login.ShowDialog();

            if (result == true && AppSession.IsAuthenticated)
            {
                _viewCache.Clear();
                _activeKey = null;
                BuildNavigation();
                ApplyUserInfo();
                NavigateTo("dashboard");
                ShowToast("Добро пожаловать", "Вы вошли как " + AppSession.FullName, true);
                Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;
            }
            else
            {
                Application.Current.Shutdown();
            }
        }

        private sealed class CommandEntry
        {
            public string Title { get; set; }
            public string Subtitle { get; set; }
            public string Category { get; set; }
            public string IconKey { get; set; }
            public Action Execute { get; set; }
        }

        private List<CommandEntry> _allCommands;

        private void EnsureCommands()
        {
            _allCommands = new List<CommandEntry>();
            foreach (var nav in _navItems)
            {
                if (!nav.IsVisible) continue;
                var key = nav.Key;
                _allCommands.Add(new CommandEntry
                {
                    Title = nav.Title,
                    Subtitle = "Перейти в раздел «" + nav.Title + "»",
                    Category = "Раздел",
                    IconKey = nav.IconKey,
                    Execute = () => NavigateTo(key)
                });
            }

            _allCommands.Add(new CommandEntry
            {
                Title = "Новая заявка",
                Subtitle = "Создать инцидент или запрос на обслуживание",
                Category = "Действие",
                IconKey = "I.Plus",
                Execute = () =>
                {
                    NavigateTo("tickets");
                    var dlg = new TicketEditorWindow(null) { Owner = this };
                    if (dlg.ShowDialog() == true) PerformFullRefresh();
                }
            });
            _allCommands.Add(new CommandEntry
            {
                Title = "Переключить тему (Тёмная / Светлая)",
                Subtitle = ThemeManager.IsDark ? "Включить светлую тему VKUI Light" : "Включить тёмную тему VKUI Dark",
                Category = "Настройка",
                IconKey = "I.Dashboard",
                Execute = () => OnToggleThemeClick(this, new RoutedEventArgs())
            });
            _allCommands.Add(new CommandEntry
            {
                Title = "Свернуть / развернуть боковое меню",
                Subtitle = "Переключить компактный режим навигации",
                Category = "Вид",
                IconKey = "I.Filter",
                Execute = () => OnToggleSidebarClick(this, new RoutedEventArgs())
            });
            _allCommands.Add(new CommandEntry
            {
                Title = "Обновить все данные",
                Subtitle = "Перечитать конфигурацию и обновить текущий раздел (F5)",
                Category = "Действие",
                IconKey = "I.Refresh",
                Execute = PerformFullRefresh
            });
            _allCommands.Add(new CommandEntry
            {
                Title = "О системе",
                Subtitle = "Сведения о версии и базе данных",
                Category = "Справка",
                IconKey = "I.About",
                Execute = () => OnAboutClick(this, new RoutedEventArgs())
            });
        }

        private void OnCommandPaletteClick(object sender, RoutedEventArgs e) => OpenCommandPalette();

        private void OpenCommandPalette()
        {
            EnsureCommands();
            CommandSearchBox.Text = string.Empty;
            CommandListBox.ItemsSource = _allCommands;
            if (_allCommands.Count > 0) CommandListBox.SelectedIndex = 0;
            CommandPaletteOverlay.Visibility = Visibility.Visible;
            CommandSearchBox.Focus();
        }

        private void CloseCommandPalette()
        {
            CommandPaletteOverlay.Visibility = Visibility.Collapsed;
        }

        private void OnCommandOverlayMouseDown(object sender, MouseButtonEventArgs e) => CloseCommandPalette();
        private void OnCommandCardMouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

        private void OnCommandSearchChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_allCommands == null) return;
            string q = (CommandSearchBox.Text ?? string.Empty).Trim().ToLowerInvariant();
            var filtered = string.IsNullOrEmpty(q)
                ? _allCommands
                : _allCommands.FindAll(c =>
                    (c.Title != null && c.Title.ToLowerInvariant().Contains(q)) ||
                    (c.Subtitle != null && c.Subtitle.ToLowerInvariant().Contains(q)) ||
                    (c.Category != null && c.Category.ToLowerInvariant().Contains(q)));
            CommandListBox.ItemsSource = filtered;
            if (filtered.Count > 0) CommandListBox.SelectedIndex = 0;
        }

        private void OnCommandBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Down && CommandListBox.Items.Count > 0)
            {
                CommandListBox.SelectedIndex = Math.Min(CommandListBox.SelectedIndex + 1, CommandListBox.Items.Count - 1);
                CommandListBox.ScrollIntoView(CommandListBox.SelectedItem);
                e.Handled = true;
            }
            else if (e.Key == Key.Up && CommandListBox.Items.Count > 0)
            {
                CommandListBox.SelectedIndex = Math.Max(CommandListBox.SelectedIndex - 1, 0);
                CommandListBox.ScrollIntoView(CommandListBox.SelectedItem);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                ExecuteSelectedCommand();
                e.Handled = true;
            }
        }

        private void OnCommandListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ExecuteSelectedCommand();
                e.Handled = true;
            }
        }

        private void OnCommandListDoubleClick(object sender, MouseButtonEventArgs e) => ExecuteSelectedCommand();

        private void ExecuteSelectedCommand()
        {
            if (CommandListBox.SelectedItem is CommandEntry entry)
            {
                CloseCommandPalette();
                entry.Execute?.Invoke();
            }
        }

        public void SetAlertState(bool hasAlerts)
        {
            if (AlertDot != null)
                AlertDot.Visibility = hasAlerts ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnAlertsClick(object sender, RoutedEventArgs e)
        {
            NavigateTo("tickets");
            ShowToast("Активные заявки", "Открыт список заявок для оперативного реагирования", true);
        }

        private void OnAboutClick(object sender, RoutedEventArgs e)
        {
            var about = new AboutWindow { Owner = this };
            about.ShowDialog();
        }
    }
}

