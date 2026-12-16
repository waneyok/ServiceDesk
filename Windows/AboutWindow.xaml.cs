using System;
using System.Windows;
using System.Windows.Input;
using ServiceDesk.Infrastructure;

namespace ServiceDesk.Windows
{
    public partial class AboutWindow : Window
    {
        public AboutWindow()
        {
            InitializeComponent();
            WindowLayout.FitToScreen(this);

            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            try
            {
                TxtEndpoint.Text = "Сервер: " + Db.ServerName + "  ·  БД: " + Db.DatabaseName;
            }
            catch
            {
                TxtEndpoint.Text = "Подключение не настроено";
            }

            TxtUser.Text = AppSession.IsAuthenticated
                ? "Пользователь: " + AppSession.FullName + " (" + AppSession.RoleName + ")"
                : "Пользователь не авторизован";

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Close();
                }
            };
        }

        private void OnTabAboutClick(object sender, RoutedEventArgs e) => SwitchTab(isGuide: false);

        private void OnTabGuideClick(object sender, RoutedEventArgs e) => SwitchTab(isGuide: true);

        private void SwitchTab(bool isGuide)
        {
            PanelAbout.Visibility = isGuide ? Visibility.Collapsed : Visibility.Visible;
            PanelGuide.Visibility = isGuide ? Visibility.Visible : Visibility.Collapsed;

            var brand = TryFindResource("B.Brand") as System.Windows.Media.Brush ?? System.Windows.Media.Brushes.DodgerBlue;
            var sec = TryFindResource("B.TextSecondary") as System.Windows.Media.Brush ?? System.Windows.Media.Brushes.Gray;

            BtnTabAbout.Background = isGuide ? System.Windows.Media.Brushes.Transparent : brand;
            BtnTabAbout.Foreground = isGuide ? sec : System.Windows.Media.Brushes.White;

            BtnTabGuide.Background = isGuide ? brand : System.Windows.Media.Brushes.Transparent;
            BtnTabGuide.Foreground = isGuide ? System.Windows.Media.Brushes.White : sec;

            BodyScroll.ScrollToTop();
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}

