using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace ServiceDesk.Windows
{
    public partial class LoginWindow : Window
    {
        private sealed class DemoAccount
        {
            public string Login { get; set; }
            public string RoleName { get; set; }
        }

        public LoginWindow()
        {
            InitializeComponent();
            WindowLayout.FitToScreen(this);
            MouseLeftButtonDown += OnWindowDrag;

            LoadDemoAccounts();
            Loaded += (s, e) =>
            {
                TxtLogin.Focus();
                RefreshConnectionStatus(showNotification: false);
            };
        }

        private void OnWindowDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void LoadDemoAccounts()
        {
            DemoAccounts.ItemsSource = new List<DemoAccount>
            {
                new DemoAccount { Login = "admin",     RoleName = "Системный администратор" },
                new DemoAccount { Login = "kovalev",   RoleName = "Руководитель отдела" },
                new DemoAccount { Login = "smirnova",  RoleName = "Сотрудник офиса" }
            };
        }

        // ------------------------------- Подключение -------------------------------

        private void RefreshConnectionStatus(bool showNotification)
        {
            string error;
            bool ok = false;

            try
            {
                Db.Reload();
                ok = Db.TryTestConnection(out error);
            }
            catch (Exception ex)
            {
                error = DbError.Explain(ex);
            }

            if (ok)
            {
                ConnBox.Background = (Brush)FindResource("B.SuccessSoft");
                ConnDot.Fill = (Brush)FindResource("B.Success");
                TxtConnState.Text = "Подключение установлено";
                TxtConnState.Foreground = (Brush)FindResource("B.Success");
                TxtConnEndpoint.Text = Db.EndpointDisplay;
                TxtConnEndpoint.Foreground = (Brush)FindResource("B.TextMuted");

                if (showNotification)
                {
                    HideError();
                    MessageDialog.ShowSuccess(this, "Подключение обновлено",
                        "Приложение перечитало файл App.config с диска и заново подключилось к серверу БД.\n\n" +
                        "Сервер: " + Db.ServerName + "\nБаза данных: " + Db.DatabaseName);
                }
            }
            else
            {
                ConnBox.Background = (Brush)FindResource("B.DangerSoft");
                ConnDot.Fill = (Brush)FindResource("B.Danger");
                TxtConnState.Text = "Нет подключения к серверу БД";
                TxtConnState.Foreground = (Brush)FindResource("B.Danger");
                TxtConnEndpoint.Text = Db.EndpointDisplay;
                TxtConnEndpoint.Foreground = (Brush)FindResource("B.TextMuted");

                if (showNotification)
                {
                    MessageDialog.ShowError(this, "Не удалось подключиться",
                        "App.config перечитан, но новый сервер недоступен.\n\n" +
                        "Сервер: " + Db.ServerName + "\nБаза данных: " + Db.DatabaseName +
                        "\n\nПричина: " + error +
                        "\n\nФайл конфигурации:\n" + Db.ConfigPath);
                }
                else if (!string.IsNullOrWhiteSpace(error))
                {
                    ShowError("Не удалось подключиться к серверу БД: " + error);
                }
            }
        }

        private void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            AnimateRefresh();
            RefreshConnectionStatus(showNotification: true);
        }

        private void AnimateRefresh()
        {
            var rotate = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(650))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            var transform = new RotateTransform();
            RefreshIcon.RenderTransform = transform;
            RefreshIcon.RenderTransformOrigin = new Point(0.5, 0.5);
            transform.BeginAnimation(RotateTransform.AngleProperty, rotate);
        }

        // ------------------------------- Пароль -------------------------------

        private void OnRevealClick(object sender, RoutedEventArgs e)
        {
            if (TxtPasswordPlain.Visibility != Visibility.Visible)
            {
                TxtPasswordPlain.Text = TxtPassword.Password;
                TxtPasswordPlain.Visibility = Visibility.Visible;
                TxtPassword.Visibility = Visibility.Collapsed;
                TxtPasswordPlain.Focus();
                TxtPasswordPlain.CaretIndex = TxtPasswordPlain.Text.Length;
            }
            else
            {
                TxtPassword.Password = TxtPasswordPlain.Text;
                TxtPassword.Visibility = Visibility.Visible;
                TxtPasswordPlain.Visibility = Visibility.Collapsed;
                TxtPassword.Focus();
            }
        }

        private string CurrentPassword
        {
            get
            {
                return TxtPasswordPlain.Visibility == Visibility.Visible
                    ? TxtPasswordPlain.Text
                    : TxtPassword.Password;
            }
        }
        private void OnPasswordChanged(object sender, RoutedEventArgs e) => UpdatePasswordPlaceholder();

        private void OnPasswordPlainChanged(object sender, TextChangedEventArgs e) => UpdatePasswordPlaceholder();

        private void UpdatePasswordPlaceholder()
        {
            bool isEmpty = TxtPasswordPlain.Visibility == Visibility.Visible
                ? string.IsNullOrEmpty(TxtPasswordPlain.Text)
                : string.IsNullOrEmpty(TxtPassword.Password);

            TxtPasswordPlaceholder.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        }
        // ------------------------------- Вход -------------------------------

        private void OnFieldKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                AttemptLogin();
            }
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F5)
            {
                e.Handled = true;
                OnRefreshClick(sender, null);
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        private void OnLoginClick(object sender, RoutedEventArgs e)
        {
            AttemptLogin();
        }

        private void AttemptLogin()
        {
            HideError();

            string login = (TxtLogin.Text ?? string.Empty).Trim();
            string password = CurrentPassword ?? string.Empty;

            if (login.Length == 0)
            {
                ShowError("Введите логин.");
                TxtLogin.Focus();
                return;
            }
            if (password.Length == 0)
            {
                ShowError("Введите пароль.");
                if (TxtPassword.Visibility == Visibility.Visible) TxtPassword.Focus();
                else TxtPasswordPlain.Focus();
                return;
            }

            BtnLogin.IsEnabled = false;
            BtnLogin.Content = "Проверка учётных данных…";

            try
            {
                var result = EmployeeRepository.Authenticate(login, password);

                if (!result.Success)
                {
                    ShowError(result.Message);
                    ShakeForm();
                    return;
                }

                var u = result.User;
                AppSession.SignIn(u.EmployeeId, u.FullName, u.Login, u.Department,
                                  u.Position, u.RoleId, u.RoleName);

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                ShowError(DbError.Explain(ex));
            }
            finally
            {
                BtnLogin.IsEnabled = true;
                BtnLogin.Content = "Войти в систему";
            }
        }

        private void OnDemoAccountClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as System.Windows.Controls.Button;
            if (btn == null || btn.Tag == null) return;

            TxtLogin.Text = btn.Tag.ToString();
            TxtPassword.Password = "12345";
            TxtPasswordPlain.Text = "12345";
            HideError();

            if (TxtPassword.Visibility == Visibility.Visible) TxtPassword.Focus();
            else TxtPasswordPlain.Focus();
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        // ------------------------------- Сообщения -------------------------------

        private void ShowError(string message)
        {
            TxtError.Text = message;
            ErrorBox.Visibility = Visibility.Visible;
        }

        private void HideError()
        {
            ErrorBox.Visibility = Visibility.Collapsed;
            TxtError.Text = string.Empty;
        }

        private void ShakeForm()
        {
            var sb = new Storyboard();
            var anim = new DoubleAnimationUsingKeyFrames();
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(-5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(200))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320))));

            var transform = new TranslateTransform();
            RootBorder.RenderTransform = transform;
            Storyboard.SetTarget(anim, RootBorder);
            Storyboard.SetTargetProperty(anim, new PropertyPath("RenderTransform.X"));
            sb.Children.Add(anim);
            sb.Begin();
        }
    }
}


