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
    public partial class TicketsView : UserControl, IRefreshableView
    {
        private readonly MainWindow _host;

        private List<TicketRow> _all = new List<TicketRow>();
        private List<TicketRow> _filtered = new List<TicketRow>();
        private bool _filtersReady;

        public bool NeedsRefresh { get; set; }

        public TicketsView(MainWindow host)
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
            BtnCreate.Visibility = AppSession.CanCreateTickets ? Visibility.Visible : Visibility.Collapsed;
            BtnEdit.Visibility = AppSession.CanEditTickets ? Visibility.Visible : Visibility.Collapsed;
            BtnDelete.Visibility = AppSession.CanDeleteTickets ? Visibility.Visible : Visibility.Collapsed;

            HeaderTitle.Text = AppSession.CanViewAllTickets
                ? "Заявки технической поддержки"
                : "Мои заявки";

            EmptyTitle.Text = AppSession.CanViewAllTickets
                ? "Заявок не найдено"
                : "У вас пока нет заявок";
            EmptyHint.Text = AppSession.CanCreateTickets
                ? "Измените параметры фильтрации или создайте новую заявку."
                : "Измените параметры фильтрации.";
        }

        private void BuildFilters()
        {
            var statuses = new List<LookupItem>
            {
                new LookupItem(0, "Все статусы"),
                new LookupItem(1, "Новая"),
                new LookupItem(2, "В работе"),
                new LookupItem(3, "Ожидает"),
                new LookupItem(4, "Решена"),
                new LookupItem(5, "Закрыта")
            };
            CmbStatus.ItemsSource = statuses;
            CmbStatus.DisplayMemberPath = "Name";
            CmbStatus.SelectedIndex = 0;

            var priorities = new List<LookupItem>
            {
                new LookupItem(0, "Все приоритеты"),
                new LookupItem(1, "Низкий"),
                new LookupItem(2, "Средний"),
                new LookupItem(3, "Высокий"),
                new LookupItem(4, "Критический")
            };
            CmbPriority.ItemsSource = priorities;
            CmbPriority.DisplayMemberPath = "Name";
            CmbPriority.SelectedIndex = 0;

            ReloadCategories();
        }

        private void ReloadCategories()
        {
            try
            {
                var cats = new List<LookupItem> { new LookupItem(0, "Все категории") };
                cats.AddRange(CategoryRepository.LoadLookup());

                int prev = 0;
                if (CmbCategory.SelectedItem is LookupItem current) prev = current.Id;

                CmbCategory.ItemsSource = cats;
                CmbCategory.DisplayMemberPath = "Name";
                CmbCategory.SelectedItem = cats.FirstOrDefault(c => c.Id == prev) ?? cats[0];
            }
            catch
            {
                // Фильтр категорий недоступен — не блокируем экран.
            }
        }

        // =============================== ЗАГРУЗКА ===============================

        public void Reload()
        {
            try
            {
                _all = AppSession.CanViewAllTickets
                    ? TicketRepository.LoadAll()
                    : TicketRepository.LoadForUser(AppSession.EmployeeId);

                ReloadCategories();
                ApplyFilters();
                RenderMiniStats();

                TxtLastUpdate.Text = "Обновлено " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(Window.GetWindow(this), "Не удалось загрузить заявки",
                    DbError.Explain(ex));
            }
        }

        // =============================== ФИЛЬТРАЦИЯ ===============================

        private void OnFilterChanged(object sender, RoutedEventArgs e)
        {
            if (!_filtersReady) return;
            ApplyFilters();
        }

        private void ApplyFilters()
        {
            IEnumerable<TicketRow> q = _all;

            // Роль «Сотрудник офиса» — только свои заявки.
            if (!AppSession.CanViewAllTickets)
                q = q.Where(t => t.AuthorId == AppSession.EmployeeId);

            string search = (TxtSearch.Text ?? string.Empty).Trim();
            if (search.Length > 0)
            {
                q = q.Where(t =>
                    Contains(t.TicketNumber, search) ||
                    Contains(t.Title, search) ||
                    Contains(t.Description, search) ||
                    Contains(t.AuthorName, search) ||
                    Contains(t.AssigneeName, search) ||
                    Contains(t.CategoryName, search) ||
                    Contains(t.EquipmentInventoryNumber, search) ||
                    Contains(t.EquipmentModelName, search));
            }

            var status = CmbStatus.SelectedItem as LookupItem;
            if (status != null && status.Id > 0)
                q = q.Where(t => t.Status == status.Name);

            var priority = CmbPriority.SelectedItem as LookupItem;
            if (priority != null && priority.Id > 0)
                q = q.Where(t => t.Priority == priority.Name);

            var category = CmbCategory.SelectedItem as LookupItem;
            if (category != null && category.Id > 0)
                q = q.Where(t => t.CategoryId == category.Id);

            if (ChkOverdue.IsChecked == true)
                q = q.Where(t => t.IsOverdue);

            _filtered = q.OrderByDescending(t => t.CreatedAt).ToList();

            Grid.ItemsSource = _filtered;
            CountLabel.Text = _filtered.Count + " из " + _all.Count + " записей";

            bool empty = _filtered.Count == 0;
            EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            Grid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

            int overdue = _filtered.Count(t => t.IsOverdue);
            FooterInfo.Text = "Показано: " + _filtered.Count +
                              "   ·   просрочено: " + overdue +
                              "   ·   без исполнителя: " + _filtered.Count(t => !t.AssigneeId.HasValue);

            UpdateButtons();
        }

        private static bool Contains(string source, string needle)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RenderMiniStats()
        {
            var source = AppSession.CanViewAllTickets
                ? _all
                : _all.Where(t => t.AuthorId == AppSession.EmployeeId).ToList();

            var stats = new List<StatTile>
            {
                new StatTile { Title = "ВСЕГО", Value = source.Count.ToString(),
                               Accent = Res("B.Brand") },
                new StatTile { Title = "НОВЫЕ", Value = source.Count(t => t.Status == "Новая").ToString(),
                               Accent = Res("B.Info") },
                new StatTile { Title = "В РАБОТЕ", Value = source.Count(t => t.Status == "В работе").ToString(),
                               Accent = Res("B.Brand") },
                new StatTile { Title = "ПРОСРОЧЕНО", Value = source.Count(t => t.IsOverdue).ToString(),
                               Accent = Res("B.Danger") },
                new StatTile { Title = "ИСПОЛНЕНО",
                               Value = source.Count(t => t.Status == "Решена" || t.Status == "Закрыта").ToString(),
                               Accent = Res("B.Success") }
            };

            MiniStats.ItemsSource = stats;
        }

        private void OnResetFiltersClick(object sender, RoutedEventArgs e)
        {
            _filtersReady = false;
            TxtSearch.Text = string.Empty;
            CmbStatus.SelectedIndex = 0;
            CmbPriority.SelectedIndex = 0;
            if (CmbCategory.Items.Count > 0) CmbCategory.SelectedIndex = 0;
            ChkOverdue.IsChecked = false;
            _filtersReady = true;
            ApplyFilters();
        }

        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            Reload();
            _host.ShowToast("Список обновлён", "Заявки перечитаны из представления vw_TicketsFull.", true);
        }

        // =============================== ТАБЛИЦА ===============================

        private void OnGridLoadingRow(object sender, DataGridRowEventArgs e)
        {
            var ticket = e.Row.DataContext as TicketRow;
            if (ticket != null && ticket.IsOverdue)
                e.Row.Background = (Brush)FindResource("B.DangerSoft");
            else
                e.Row.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
        }

        private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool hasSelection = Grid.SelectedItem != null;

            BtnEdit.IsEnabled = hasSelection && AppSession.CanEditTickets;
            BtnDelete.IsEnabled = hasSelection && AppSession.CanDeleteTickets;

            if (!AppSession.CanEditTickets) BtnEdit.ToolTip = "Недостаточно прав для изменения заявок";
            if (!AppSession.CanDeleteTickets) BtnDelete.ToolTip = "Удаление заявок доступно только администратору";
        }

        private void OnGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (Grid.SelectedItem == null) return;
            OnEditClick(sender, null);
        }

        public void SelectTicket(int ticketId)
        {
            if (_all.Count == 0) Reload();

            // Сбрасываем фильтры, чтобы заявка точно была видна.
            _filtersReady = false;
            TxtSearch.Text = string.Empty;
            CmbStatus.SelectedIndex = 0;
            CmbPriority.SelectedIndex = 0;
            if (CmbCategory.Items.Count > 0) CmbCategory.SelectedIndex = 0;
            ChkOverdue.IsChecked = false;
            _filtersReady = true;
            ApplyFilters();

            var target = _filtered.FirstOrDefault(t => t.TicketId == ticketId);
            if (target != null)
            {
                Grid.SelectedItem = target;
                Grid.ScrollIntoView(target);
            }
        }

        // =============================== CRUD ===============================

        private void OnCreateClick(object sender, RoutedEventArgs e)
        {
            var editor = new TicketEditorWindow(null) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Заявка создана",
                    "Новая заявка зарегистрирована. Триггер БД зафиксировал запись в журнале аудита.", true);
            }
        }

        private void OnEditClick(object sender, RoutedEventArgs e)
        {
            var row = Grid.SelectedItem as TicketRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Заявка не выбрана",
                    "Выберите заявку в таблице, чтобы открыть её для редактирования.");
                return;
            }

            if (!AppSession.CanEditTickets)
            {
                MessageDialog.ShowWarning(Window.GetWindow(this), "Доступ ограничен",
                    "Изменение заявок доступно системному администратору и руководителю отдела.");
                return;
            }

            var editor = new TicketEditorWindow(row) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Заявка обновлена",
                    "Изменения сохранены. Триггер TR_Tickets_AfterUpdate записал их в журнал аудита.", true);
            }
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            var row = Grid.SelectedItem as TicketRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Заявка не выбрана",
                    "Выберите заявку в таблице, чтобы удалить её.");
                return;
            }

            if (!AppSession.CanDeleteTickets)
            {
                MessageDialog.ShowWarning(Window.GetWindow(this), "Доступ ограничен",
                    "Удаление заявок доступно только системному администратору.");
                return;
            }

            bool ok = MessageDialog.Confirm(Window.GetWindow(this), "Удалить заявку?",
                "Заявка " + row.TicketNumber + " «" + row.Title + "» будет удалена безвозвратно.\n\n" +
                "Вместе с заявкой каскадно удалятся связанные записи журнала аудита.",
                "Удалить", "Отмена", MessageDialog.DialogKind.Warning);

            if (!ok) return;

            bool done = _host.SafeRun(() => TicketRepository.Delete(row.TicketId), "Не удалось удалить заявку");
            if (done)
            {
                Reload();
                _host.ShowToast("Заявка удалена", "Заявка " + row.TicketNumber + " удалена из базы данных.", true);
            }
        }

        private Brush Res(string key)
        {
            var res = TryFindResource(key) ?? Application.Current.TryFindResource(key);
            return res as Brush ?? Brushes.Gray;
        }
    }
}
