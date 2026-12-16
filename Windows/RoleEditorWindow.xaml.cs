using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Windows
{
    public partial class RoleEditorWindow : Window
    {
        private readonly RoleRow _original;
        private readonly bool _isEdit;

        public RoleEditorWindow(RoleRow role)
        {
            InitializeComponent();
            WindowLayout.FitToScreen(this);

            _original = role;
            _isEdit = role != null;

            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
                {
                    try { DragMove(); } catch { }
                }
            };

            if (_isEdit)
            {
                HeaderTitle.Text = "Роль «" + _original.RoleName + "»";
                HeaderIcon.Data = (Geometry)FindResource("I.Edit");
                BtnSave.Content = "Сохранить изменения";

                TxtName.Text = _original.RoleName;
                TxtDescription.Text = _original.Description ?? string.Empty;

                if (_original.EmployeesCount > 0)
                {
                    WarningBox.Visibility = Visibility.Visible;
                    TxtWarning.Text = "Роль назначена " + _original.EmployeesCount +
                                      " сотрудник(ам). Переименование изменит подпись роли у них в интерфейсе. " +
                                      "Изменение названий базовых ролей может повлиять на разграничение прав.";
                }
            }

            Loaded += (s, e) => TxtName.Focus();
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            HideError();

            string name = (TxtName.Text ?? string.Empty).Trim();
            string description = (TxtDescription.Text ?? string.Empty).Trim();

            if (name.Length == 0)
            {
                ShowError("Укажите название роли.");
                TxtName.Focus();
                return;
            }
            if (name.Length > 50)
            {
                ShowError("Название роли не должно превышать 50 символов.");
                TxtName.Focus();
                return;
            }
            if (description.Length > 250)
            {
                ShowError("Описание не должно превышать 250 символов.");
                TxtDescription.Focus();
                return;
            }

            BtnSave.IsEnabled = false;
            BtnSave.Content = "Сохранение…";

            try
            {
                if (_isEdit)
                    RoleRepository.Update(_original.RoleId, name, description.Length > 0 ? description : null);
                else
                    RoleRepository.Insert(name, description.Length > 0 ? description : null);

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                ShowError(DbError.Explain(ex));
            }
            finally
            {
                BtnSave.IsEnabled = true;
                BtnSave.Content = _isEdit ? "Сохранить изменения" : "Сохранить";
            }
        }

        private void ShowError(string message)
        {
            TxtError.Text = message;
            ErrorBox.Visibility = Visibility.Visible;
        }

        private void HideError()
        {
            ErrorBox.Visibility = Visibility.Collapsed;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                DialogResult = false;
                Close();
            }
        }
    }
}


