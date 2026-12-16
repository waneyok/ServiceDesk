using System.Windows;
using ServiceDesk.Infrastructure;
using System.Windows.Input;
using System.Windows.Media;

namespace ServiceDesk.Windows
{
    public partial class MessageDialog : Window
    {
        public enum DialogKind
        {
            Info,
            Success,
            Warning,
            Error,
            Question
        }

        private bool _result;


        public MessageDialog()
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
        }

        internal void ConfigureForDiagnostics(DialogKind kind, string title, string message,
                                              string okText, string cancelText)
        {
            Configure(kind, title, message, null, okText, cancelText);
        }

        private void Configure(DialogKind kind, string title, string message, string subtitle,
                               string okText, string cancelText)
        {
            TxtTitle.Text = title;
            TxtMessage.Text = message;

            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                TxtSubtitle.Text = subtitle;
                TxtSubtitle.Visibility = Visibility.Visible;
            }

            BtnOk.Content = okText ?? "OK";

            if (cancelText != null)
            {
                BtnCancel.Content = cancelText;
                BtnCancel.Visibility = Visibility.Visible;
            }

            ApplyKind(kind);
        }

        private void ApplyKind(DialogKind kind)
        {
            string bg, fg, geometry;

            switch (kind)
            {
                case DialogKind.Success:
                    bg = "#FFE6F7EF"; fg = "#FF12B76A"; geometry = "I.Check";
                    break;
                case DialogKind.Warning:
                    bg = "#FFFFF4E5"; fg = "#FFF79009"; geometry = "I.Warning";
                    break;
                case DialogKind.Error:
                    bg = "#FFFEECEB"; fg = "#FFF04438"; geometry = "I.Warning";
                    break;
                case DialogKind.Question:
                    bg = "#FFF2E9FF"; fg = "#FF7700FF"; geometry = "I.About";
                    break;
                default:
                    bg = "#FFE8F2FE"; fg = "#FF2E90FA"; geometry = "I.About";
                    break;
            }

            IconBox.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bg));
            IconPath.Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fg));
            IconPath.Data = (Geometry)FindResource(geometry);
        }

        private void OnOkClick(object sender, RoutedEventArgs e)
        {
            _result = true;
            DialogResult = true;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            _result = false;
            DialogResult = false;
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            _result = false;
            DialogResult = false;
        }

        // ------------------------------ Статические помощники ------------------------------

        private static Window OwnerOrNull(Window owner)
        {
            if (owner != null && owner.IsVisible) return owner;
            return Application.Current != null ? Application.Current.MainWindow : null;
        }


        public static void ShowInfo(Window owner, string title, string message, string subtitle = null)
        {
            var d = new MessageDialog();
            var o = OwnerOrNull(owner);
            if (o != null && o != d) d.Owner = o;
            d.Configure(DialogKind.Info, title, message, subtitle, "Понятно", null);
            d.ShowDialog();
        }

        public static void ShowSuccess(Window owner, string title, string message, string subtitle = null)
        {
            var d = new MessageDialog();
            var o = OwnerOrNull(owner);
            if (o != null && o != d) d.Owner = o;
            d.Configure(DialogKind.Success, title, message, subtitle, "Отлично", null);
            d.ShowDialog();
        }

        public static void ShowWarning(Window owner, string title, string message, string subtitle = null)
        {
            var d = new MessageDialog();
            var o = OwnerOrNull(owner);
            if (o != null && o != d) d.Owner = o;
            d.Configure(DialogKind.Warning, title, message, subtitle, "Понятно", null);
            d.ShowDialog();
        }

        public static void ShowError(Window owner, string title, string message, string subtitle = null)
        {
            var d = new MessageDialog();
            var o = OwnerOrNull(owner);
            if (o != null && o != d) d.Owner = o;
            d.Configure(DialogKind.Error, title, message, subtitle, "Закрыть", null);
            d.ShowDialog();
        }

        /// <summary>Диалог подтверждения. true — пользователь подтвердил действие.</summary>
        public static bool Confirm(Window owner, string title, string message,
                                   string okText = "Подтвердить", string cancelText = "Отмена",
                                   DialogKind kind = DialogKind.Question)
        {
            var d = new MessageDialog();
            var o = OwnerOrNull(owner);
            if (o != null && o != d) d.Owner = o;
            d.Configure(kind, title, message, null, okText, cancelText);
            d.ShowDialog();
            return d._result;
        }
    }
}





