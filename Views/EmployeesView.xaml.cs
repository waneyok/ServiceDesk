using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;
using ServiceDesk.Windows;

namespace ServiceDesk.Views
{
    public partial class EmployeesView : UserControl, IRefreshableView
    {
        private readonly MainWindow _host;

        private List<EmployeeRow> _all = new List<EmployeeRow>();
        private List<EmployeeRow> _filtered = new List<EmployeeRow>();
        private bool _filtersReady;

        public bool NeedsRefresh { get; set; }

        public EmployeesView(MainWindow host)
        {
            InitializeComponent();
            _host = host;

            ConfigurePermissions();
            BuildFilters();
            _filtersReady = true;

            Loaded += (s, e) =>
            {
                if (_all.Count == 0) Reload();
            };
        }

        private void ConfigurePermissions()
        {
            bool canManage = AppSession.CanManageEmployees;

            BtnCreate.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
            BtnEdit.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
            BtnDelete.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;

            if (!canManage)
                FooterInfo.Text = "Режим просмотра: управление учётными записями доступно администратору.";
        }

        private void BuildFilters()
        {
            var roles = new List<LookupItem> { new LookupItem(0, "Все роли") };
            try
            {
                roles.AddRange(RoleRepository.LoadLookup());
            }
            catch { }

            CmbRole.ItemsSource = roles;
            CmbRole.DisplayMemberPath = "Name";
            CmbRole.SelectedIndex = 0;
        }

        // =============================== ЗАГРУЗКА ===============================

        public void Reload()
        {
            try
            {
                _all = EmployeeRepository.LoadAll();
                ApplyFilters();
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(Window.GetWindow(this), "Не удалось загрузить сотрудников",
                    DbError.Explain(ex));
            }
        }

        private void ApplyFilters()
        {
            IEnumerable<EmployeeRow> q = _all;

            string search = (TxtSearch.Text ?? string.Empty).Trim();
            if (search.Length > 0)
            {
                q = q.Where(e =>
                    Contains(e.FullName, search) ||
                    Contains(e.Login, search) ||
                    Contains(e.Department, search) ||
                    Contains(e.Position, search) ||
                    Contains(e.PhoneInternal, search) ||
                    Contains(e.Email, search) ||
                    Contains(e.OfficeRoom, search));
            }

            var role = CmbRole.SelectedItem as LookupItem;
            if (role != null && role.Id > 0)
                q = q.Where(e => e.RoleId == role.Id);

            if (ChkActiveOnly.IsChecked == true)
                q = q.Where(e => e.IsActive);

            _filtered = q.OrderBy(e => e.FullName).ToList();

            Grid.ItemsSource = _filtered;
            CountLabel.Text = _filtered.Count + " из " + _all.Count + " записей";

            bool empty = _filtered.Count == 0;
            EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            Grid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

            FooterInfo.Text = "Показано: " + _filtered.Count +
                              "   ·   активных: " + _filtered.Count(e => e.IsActive) +
                              "   ·   заблокированных: " + _filtered.Count(e => !e.IsActive);

            UpdateButtons();
        }

        private static bool Contains(string source, string needle)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OnFilterChanged(object sender, RoutedEventArgs e)
        {
            if (!_filtersReady) return;
            ApplyFilters();
        }

        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            Reload();
            _host.ShowToast("Список обновлён", "Данные сотрудников перечитаны из БД.", true);
        }

        // =============================== ТАБЛИЦА ===============================

        private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool hasSelection = Grid.SelectedItem != null;
            bool canManage = AppSession.CanManageEmployees;

            BtnEdit.IsEnabled = hasSelection && canManage;
            BtnDelete.IsEnabled = hasSelection && canManage;
        }

        private void OnGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (Grid.SelectedItem == null) return;
            OnEditClick(sender, null);
        }

        // =============================== CRUD ===============================

        private void OnCreateClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageEmployees) { Deny(); return; }

            var editor = new EmployeeEditorWindow(null) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Сотрудник добавлен", "Учётная запись создана, пароль сохранён в виде SHA-256.", true);
            }
        }

        private void OnEditClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageEmployees) { Deny(); return; }

            var row = Grid.SelectedItem as EmployeeRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Сотрудник не выбран",
                    "Выберите сотрудника в таблице.");
                return;
            }

            var editor = new EmployeeEditorWindow(row) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Данные обновлены", "Изменения учётной записи сохранены.", true);
            }
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageEmployees) { Deny(); return; }

            var row = Grid.SelectedItem as EmployeeRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Сотрудник не выбран",
                    "Выберите сотрудника для удаления.");
                return;
            }

            if (row.EmployeeId == AppSession.EmployeeId)
            {
                MessageDialog.ShowWarning(Window.GetWindow(this), "Операция запрещена",
                    "Нельзя удалить собственную учётную запись, под которой выполнен вход.");
                return;
            }

            int related = 0;
            try { related = EmployeeRepository.CountRelatedTickets(row.EmployeeId); }
            catch { }

            string extra = related > 0
                ? "\n\nВнимание: сотрудник связан с " + related + " заявк. " +
                  "Удаление будет отклонено ограничением внешнего ключа — " +
                  "рекомендуется вместо удаления снять флаг «Активен»."
                : string.Empty;

            bool ok = MessageDialog.Confirm(Window.GetWindow(this), "Удалить сотрудника?",
                "Учётная запись «" + row.FullName + "» (" + row.Login + ") будет удалена безвозвратно." + extra,
                "Удалить", "Отмена", MessageDialog.DialogKind.Warning);

            if (!ok) return;

            bool done = _host.SafeRun(() => EmployeeRepository.Delete(row.EmployeeId),
                                      "Не удалось удалить сотрудника");
            if (done)
            {
                Reload();
                _host.ShowToast("Сотрудник удалён", "Учётная запись " + row.Login + " удалена.", true);
            }
        }

        private void Deny()
        {
            MessageDialog.ShowWarning(Window.GetWindow(this), "Доступ ограничен",
                "Управление сотрудниками доступно только системному администратору.");
        }
    }
}
