using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;
using ServiceDesk.Windows;

namespace ServiceDesk.Views
{
    public partial class RolesView : UserControl, IRefreshableView
    {
        private readonly MainWindow _host;
        private List<RoleRow> _all = new List<RoleRow>();

        public bool NeedsRefresh { get; set; }

        public RolesView(MainWindow host)
        {
            InitializeComponent();
            _host = host;

            bool canManage = AppSession.CanManageRoles;
            BtnCreate.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
            BtnEdit.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
            BtnDelete.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;

            Loaded += (s, e) =>
            {
                if (_all.Count == 0) Reload();
            };
        }

        public void Reload()
        {
            try
            {
                _all = RoleRepository.LoadAll();
                RoleCards.ItemsSource = _all;
                Grid.ItemsSource = _all;

                CountLabel.Text = _all.Count + " ролей · " + _all.Sum(r => r.EmployeesCount) + " назначений";
                UpdateButtons();
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(Window.GetWindow(this), "Не удалось загрузить роли",
                    DbError.Explain(ex));
            }
        }

        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            Reload();
            _host.ShowToast("Справочник обновлён", "Роли доступа перечитаны из БД.", true);
        }

        private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool hasSelection = Grid.SelectedItem != null;
            bool canManage = AppSession.CanManageRoles;

            BtnEdit.IsEnabled = hasSelection && canManage;
            BtnDelete.IsEnabled = hasSelection && canManage;
        }

        private void OnGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (Grid.SelectedItem == null) return;
            OnEditClick(sender, null);
        }

        private void OnCreateClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageRoles) { Deny(); return; }

            var editor = new RoleEditorWindow(null) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Роль добавлена", "Новая роль сохранена в справочнике.", true);
            }
        }

        private void OnEditClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageRoles) { Deny(); return; }

            var row = Grid.SelectedItem as RoleRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Роль не выбрана",
                    "Выберите роль в таблице или карточке.");
                return;
            }

            var editor = new RoleEditorWindow(row) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Роль обновлена", "Изменения роли сохранены.", true);
            }
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageRoles) { Deny(); return; }

            var row = Grid.SelectedItem as RoleRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Роль не выбрана",
                    "Выберите роль для удаления.");
                return;
            }

            if (row.EmployeesCount > 0)
            {
                MessageDialog.ShowWarning(Window.GetWindow(this), "Удаление невозможно",
                    "Роль «" + row.RoleName + "» назначена " + row.EmployeesCount +
                    " сотрудник(ам). Ограничение FK_Employees_Roles не позволит её удалить.\n\n" +
                    "Сначала назначьте сотрудникам другую роль.");
                return;
            }

            bool ok = MessageDialog.Confirm(Window.GetWindow(this), "Удалить роль?",
                "Роль «" + row.RoleName + "» будет удалена из справочника.",
                "Удалить", "Отмена", MessageDialog.DialogKind.Warning);

            if (!ok) return;

            bool done = _host.SafeRun(() => RoleRepository.Delete(row.RoleId), "Не удалось удалить роль");
            if (done)
            {
                Reload();
                _host.ShowToast("Роль удалена", "Запись удалена из справочника ролей.", true);
            }
        }

        private void OnOpenEmployeesClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null || btn.Tag == null) return;

            _host.NavigateToSection("employees");
        }

        private void Deny()
        {
            MessageDialog.ShowWarning(Window.GetWindow(this), "Доступ ограничен",
                "Управление ролями доступно только системному администратору.");
        }
    }
}
