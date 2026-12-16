using System;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using ServiceDesk.Infrastructure;
using ServiceDesk.Windows;

namespace ServiceDesk
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Русская локаль форматирования дат/чисел во всём приложении.
            FrameworkElement.LanguageProperty.OverrideMetadata(
                typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("ru-RU")));

            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

            ShutdownMode = ShutdownMode.OnExplicitShutdown;

#if DEBUG
            // Служебные режимы (доступны только в Debug-сборке):
            //   ServiceDesk.exe --shots <каталог> [раздел] [роль]
            //   ServiceDesk.exe --selftest <файл-отчёта>
            if (Diagnostics.ScreenshotTool.TryRun(e.Args))
                return;

            if (Diagnostics.SelfTest.TryRun(e.Args))
                return;
#endif

            var login = new LoginWindow();
            bool? result = login.ShowDialog();

            if (result == true && AppSession.IsAuthenticated)
            {
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                var main = new MainWindow();
                MainWindow = main;
                main.Show();
            }
            else
            {
                Shutdown();
            }
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;

            MessageDialog.ShowError(Current != null ? Current.MainWindow : null,
                "Непредвиденная ошибка",
                "При выполнении операции произошла ошибка:\n\n" + DbError.Explain(e.Exception));
        }

        private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var ex = e.ExceptionObject as Exception;
            MessageBox.Show(
                ex != null ? DbError.Explain(ex) : "Неизвестная критическая ошибка.",
                "Критическая ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}

