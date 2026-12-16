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
    public partial class EquipmentView : UserControl, IRefreshableView
    {
        private readonly MainWindow _host;

        private List<EquipmentRow> _all = new List<EquipmentRow>();
        private List<EquipmentRow> _filtered = new List<EquipmentRow>();
        private bool _filtersReady;

        public bool NeedsRefresh { get; set; }

        public EquipmentView(MainWindow host)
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
            bool canManage = AppSession.CanManageEquipment;

            BtnCreate.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
            BtnEdit.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
            BtnDelete.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;

            if (AppSession.IsOfficeEmployee)
                HeaderTitle.Text = "Закреплённое за вами оборудование";
        }

        private void BuildFilters()
        {
            var statuses = new List<LookupItem>
            {
                new LookupItem(0, "Все статусы"),
                new LookupItem(1, "В работе"),
                new LookupItem(2, "На складе"),
                new LookupItem(3, "В ремонте"),
                new LookupItem(4, "Списано")
            };

            CmbStatus.ItemsSource = statuses;
            CmbStatus.DisplayMemberPath = "Name";
            CmbStatus.SelectedIndex = 0;
        }

        // =============================== ЗАГРУЗКА ===============================

        public void Reload()
        {
            try
            {
                _all = AppSession.CanManageEquipment
                    ? EquipmentRepository.LoadAll()
                    : EquipmentRepository.LoadAssignedTo(AppSession.EmployeeId);

                ApplyFilters();
                RenderStatusTiles();
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(Window.GetWindow(this), "Не удалось загрузить оборудование",
                    DbError.Explain(ex));
            }
        }

        private void ApplyFilters()
        {
            IEnumerable<EquipmentRow> q = _all;

            string search = (TxtSearch.Text ?? string.Empty).Trim();
            if (search.Length > 0)
            {
                q = q.Where(e =>
                    Contains(e.InventoryNumber, search) ||
                    Contains(e.SerialNumber, search) ||
                    Contains(e.ModelName, search) ||
                    Contains(e.EquipmentType, search) ||
                    Contains(e.Location, search) ||
                    Contains(e.AssignedToEmployeeName, search) ||
                    Contains(e.Notes, search));
            }

            var status = CmbStatus.SelectedItem as LookupItem;
            if (status != null && status.Id > 0)
                q = q.Where(e => e.Status == status.Name);

            _filtered = q.OrderBy(e => e.InventoryNumber).ToList();

            Grid.ItemsSource = _filtered;
            CountLabel.Text = _filtered.Count + " из " + _all.Count + " единиц";

            bool empty = _filtered.Count == 0;
            EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            Grid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

            FooterInfo.Text = "Показано: " + _filtered.Count +
                              "   ·   на гарантии: " + _filtered.Count(e => !e.IsWarrantyExpired && e.WarrantyUntil.HasValue) +
                              "   ·   гарантия истекла: " + _filtered.Count(e => e.IsWarrantyExpired);

            UpdateButtons();
        }

        private static bool Contains(string source, string needle)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RenderStatusTiles()
        {
            var source = _all;
            var tiles = new List<StatTile>
            {
                new StatTile { Title = "ВСЕГО", Value = source.Count.ToString(), Accent = Res("B.Brand") },
                new StatTile { Title = "В РАБОТЕ",
                               Value = source.Count(e => e.Status == "В работе").ToString(),
                               Accent = Res("B.Success") },
                new StatTile { Title = "НА СКЛАДЕ",
                               Value = source.Count(e => e.Status == "На складе").ToString(),
                               Accent = Res("B.Info") },
                new StatTile { Title = "В РЕМОНТЕ",
                               Value = source.Count(e => e.Status == "В ремонте").ToString(),
                               Accent = Res("B.Warning") },
                new StatTile { Title = "СПИСАНО",
                               Value = source.Count(e => e.Status == "Списано").ToString(),
                               Accent = Res("B.Danger") }
            };

            StatusTiles.ItemsSource = tiles;
        }

        private void OnFilterChanged(object sender, RoutedEventArgs e)
        {
            if (!_filtersReady) return;
            ApplyFilters();
        }

        private void OnResetFiltersClick(object sender, RoutedEventArgs e)
        {
            _filtersReady = false;
            TxtSearch.Text = string.Empty;
            CmbStatus.SelectedIndex = 0;
            _filtersReady = true;
            ApplyFilters();
        }

        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            Reload();
            _host.ShowToast("Список обновлён", "Данные об оборудовании перечитаны из БД.", true);
        }

        // =============================== ТАБЛИЦА ===============================

        private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool hasSelection = Grid.SelectedItem != null;
            bool canManage = AppSession.CanManageEquipment;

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
            if (!AppSession.CanManageEquipment) { Deny(); return; }

            var editor = new EquipmentEditorWindow(null) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Оборудование добавлено", "Новая единица техники зарегистрирована.", true);
            }
        }

        private void OnEditClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageEquipment) { Deny(); return; }

            var row = Grid.SelectedItem as EquipmentRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Запись не выбрана",
                    "Выберите единицу оборудования в таблице.");
                return;
            }

            var editor = new EquipmentEditorWindow(row) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Данные обновлены", "Изменения по оборудованию сохранены.", true);
            }
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageEquipment) { Deny(); return; }

            var row = Grid.SelectedItem as EquipmentRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Запись не выбрана",
                    "Выберите единицу оборудования для удаления.");
                return;
            }

            int used = 0;
            try
            {
                used = EquipmentRepository.CountUsedInTickets(row.EquipmentId);
            }
            catch { }

            string extra = used > 0
                ? "\n\nВнимание: оборудование указано в " + used + " заявк. " +
                  "Связь будет разорвана (EquipmentId станет NULL) благодаря ON DELETE SET NULL."
                : string.Empty;

            bool ok = MessageDialog.Confirm(Window.GetWindow(this), "Удалить оборудование?",
                "«" + row.InventoryNumber + " · " + row.ModelName + "» будет удалено из инвентарного учёта." + extra,
                "Удалить", "Отмена", MessageDialog.DialogKind.Warning);

            if (!ok) return;

            bool done = _host.SafeRun(() => EquipmentRepository.Delete(row.EquipmentId),
                                      "Не удалось удалить оборудование");
            if (done)
            {
                Reload();
                _host.ShowToast("Оборудование удалено",
                    "Запись " + row.InventoryNumber + " удалена из инвентарного учёта.", true);
            }
        }

        private void Deny()
        {
            MessageDialog.ShowWarning(Window.GetWindow(this), "Доступ ограничен",
                "Управление инвентарным учётом доступно только системному администратору.");
        }

        private Brush Res(string key)
        {
            var res = TryFindResource(key) ?? Application.Current.TryFindResource(key);
            return res as Brush ?? Brushes.Gray;
        }
    }
}
