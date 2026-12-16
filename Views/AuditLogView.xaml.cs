using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;
using ServiceDesk.Windows;

namespace ServiceDesk.Views
{
    public partial class AuditLogView : UserControl, IRefreshableView
    {
        private readonly MainWindow _host;

        private List<AuditRow> _all = new List<AuditRow>();
        private List<AuditRow> _filtered = new List<AuditRow>();
        private bool _filtersReady;

        public bool NeedsRefresh { get; set; }

        public AuditLogView(MainWindow host)
        {
            InitializeComponent();
            _host = host;

            BuildFilters();
            _filtersReady = true;

            Loaded += (s, e) =>
            {
                if (_all.Count == 0) Reload();
            };
        }

        private void BuildFilters()
        {
            var actions = new List<LookupItem> { new LookupItem(0, "Все действия") };
            try
            {
                int i = 1;
                foreach (var a in AuditRepository.LoadActionTypes())
                    actions.Add(new LookupItem(i++, a));
            }
            catch { }

            CmbAction.ItemsSource = actions;
            CmbAction.DisplayMemberPath = "Name";
            CmbAction.SelectedIndex = 0;

            var employees = new List<LookupItem> { new LookupItem(0, "Все сотрудники") };
            try
            {
                employees.AddRange(EmployeeRepository.LoadAssignableEmployees());
            }
            catch { }

            CmbEmployee.ItemsSource = employees;
            CmbEmployee.SelectedIndex = 0;
        }

        public void Reload()
        {
            try
            {
                _all = AuditRepository.LoadAll();
                ApplyFilters();
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(Window.GetWindow(this), "Не удалось загрузить журнал аудита",
                    DbError.Explain(ex));
            }
        }

        private void ApplyFilters()
        {
            IEnumerable<AuditRow> q = _all;

            string search = (TxtSearch.Text ?? string.Empty).Trim();
            if (search.Length > 0)
            {
                q = q.Where(a =>
                    Contains(a.TicketNumber, search) ||
                    Contains(a.TicketTitle, search) ||
                    Contains(a.EmployeeName, search) ||
                    Contains(a.ActionType, search) ||
                    Contains(a.Details, search) ||
                    Contains(a.OldValue, search) ||
                    Contains(a.NewValue, search) ||
                    a.TicketId.ToString() == search);
            }

            var action = CmbAction.SelectedItem as LookupItem;
            if (action != null && action.Id > 0)
                q = q.Where(a => a.ActionType == action.Name);

            var employee = CmbEmployee.SelectedItem as LookupItem;
            if (employee != null && employee.Id > 0)
                q = q.Where(a => a.ChangedByEmployeeId == employee.Id);

            _filtered = q.ToList();

            Grid.ItemsSource = _filtered;
            CountLabel.Text = _filtered.Count + " из " + _all.Count + " записей";

            bool empty = _filtered.Count == 0;
            EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            Grid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

            FooterInfo.Text = "Показано: " + _filtered.Count +
                              "   ·   всего в журнале: " + _all.Count;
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

        private void OnResetFiltersClick(object sender, RoutedEventArgs e)
        {
            _filtersReady = false;
            TxtSearch.Text = string.Empty;
            if (CmbAction.Items.Count > 0) CmbAction.SelectedIndex = 0;
            if (CmbEmployee.Items.Count > 0) CmbEmployee.SelectedIndex = 0;
            _filtersReady = true;
            ApplyFilters();
        }

        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            Reload();
            _host.ShowToast("Журнал обновлён", "Записи аудита перечитаны из базы данных.", true);
        }

        private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Подробности доступны во всплывающей подсказке и при экспорте.
        }

        private void OnExportClick(object sender, RoutedEventArgs e)
        {
            if (_filtered.Count == 0)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Нечего экспортировать",
                    "В журнале нет записей, удовлетворяющих текущим фильтрам.");
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("Дата и время\tДействие\tЗаявка\tИзменил\tБыло\tСтало\tДетали");

            foreach (var a in _filtered)
            {
                sb.AppendLine(string.Join("\t", new[]
                {
                    a.ChangedAtDisplay,
                    a.ActionType,
                    a.TicketDisplay,
                    a.EmployeeDisplay,
                    a.OldValueDisplay,
                    a.NewValueDisplay,
                    (a.Details ?? string.Empty).Replace("\t", " ").Replace("\n", " ")
                }));
            }

            try
            {
                Clipboard.SetText(sb.ToString());
                _host.ShowToast("Скопировано в буфер",
                    "Журнал аудита (" + _filtered.Count + " записей) скопирован в буфер обмена. " +
                    "Вставьте его в Excel или Word.", true);
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(Window.GetWindow(this), "Не удалось скопировать",
                    DbError.Explain(ex));
            }
        }
    }
}
