using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Windows
{
    public partial class TicketEditorWindow : Window
    {
        private readonly TicketRow _original;
        private readonly bool _isEdit;

        private List<LookupItem> _categories = new List<LookupItem>();
        private Dictionary<int, int> _slaByCategory = new Dictionary<int, int>();

        private bool _suppressDeadlineRecalc;

        private static readonly string[] Statuses = { "Новая", "В работе", "Ожидает", "Решена", "Закрыта" };
        private static readonly string[] Priorities = { "Низкий", "Средний", "Высокий", "Критический" };

        public TicketEditorWindow(TicketRow ticket)
        {
            InitializeComponent();
            WindowLayout.FitToScreen(this);

            _original = ticket;
            _isEdit = ticket != null;

            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
                {
                    try { DragMove(); } catch { }
                }
            };

            ConfigureMode();
            LoadLookups();
            PopulateFields();

            Loaded += (s, e) => TxtTitle.Focus();
        }

        private void ConfigureMode()
        {
            if (_isEdit)
            {
                HeaderTitle.Text = "Заявка " + _original.TicketNumber;
                HeaderSub.Text = "Редактирование обращения технической поддержки";
                HeaderIcon.Data = (Geometry)FindResource("I.Edit");
                InfoBox.Visibility = Visibility.Visible;
                BtnSave.Content = "Сохранить изменения";

                TxtInfoNumber.Text = _original.TicketNumber;
                TxtInfoAuthor.Text = _original.AuthorName;
                TxtInfoCreated.Text = _original.CreatedAt.ToString("dd.MM.yyyy HH:mm");
                TxtInfoDeadline.Text = _original.DeadlineAt.ToString("dd.MM.yyyy HH:mm");
            }
            else
            {
                HeaderTitle.Text = "Новая заявка";
                HeaderSub.Text = "Регистрация обращения в техническую поддержку";
                HeaderIcon.Data = (Geometry)FindResource("I.Plus");
                BtnSave.Content = "Создать заявку";
            }

            // Автор: сотрудник офиса всегда создаёт заявку от себя.
            bool canChooseAuthor = AppSession.CanEditTickets;
            CmbAuthor.IsEnabled = canChooseAuthor && !_isEdit;
            LblAuthor.Text = canChooseAuthor ? "Автор заявки" : "Автор заявки (вы)";

            // Рядовой сотрудник не управляет статусом, приоритетом и исполнителем.
            bool canManage = AppSession.CanEditTickets;
            CmbStatus.IsEnabled = canManage;
            CmbPriority.IsEnabled = canManage;
            CmbAssignee.IsEnabled = canManage;
            CmbCategory.IsEnabled = _isEdit ? canManage : true;

            if (!canManage)
            {
                FooterHint.Text = "Вы можете описать проблему — маршрутизацию выполнит служба поддержки.";
            }
        }

        private void LoadLookups()
        {
            // Статусы
            CmbStatus.ItemsSource = Statuses.Select(s => new LookupItem(0, s)).ToList();
            CmbStatus.DisplayMemberPath = "Name";
            CmbStatus.SelectedItem = CmbStatus.Items.Cast<LookupItem>().FirstOrDefault(x => x.Name == "Новая");

            // Приоритеты
            CmbPriority.ItemsSource = Priorities.Select(p => new LookupItem(0, p)).ToList();
            CmbPriority.DisplayMemberPath = "Name";
            CmbPriority.SelectedItem = CmbPriority.Items.Cast<LookupItem>().FirstOrDefault(x => x.Name == "Средний");

            // Категории (с нормативами SLA)
            try
            {
                _categories = CategoryRepository.LoadLookup();
                _slaByCategory = LoadSlaMap();
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(this, "Не удалось загрузить справочники", DbError.Explain(ex));
            }

            CmbCategory.ItemsSource = _categories;
            CmbCategory.DisplayMemberPath = "Name";

            // Сотрудники
            try
            {
                var employees = new List<LookupItem> { new LookupItem(0, "— Не назначен —") };
                employees.AddRange(EmployeeRepository.LoadAssignableEmployees());
                CmbAssignee.ItemsSource = employees;
                CmbAssignee.SelectedIndex = 0;

                var authors = new List<LookupItem>();
                authors.AddRange(EmployeeRepository.LoadAssignableEmployees());
                CmbAuthor.ItemsSource = authors;

                var me = authors.FirstOrDefault(x => x.Id == AppSession.EmployeeId);
                if (me != null) CmbAuthor.SelectedItem = me;
                else if (authors.Count > 0) CmbAuthor.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(this, "Не удалось загрузить сотрудников", DbError.Explain(ex));
            }

            // Оборудование
            try
            {
                var equipment = new List<LookupItem> { new LookupItem(0, "— Не привязано —") };
                foreach (var e in EquipmentRepository.LoadAll())
                    equipment.Add(new LookupItem(e.EquipmentId, e.InventoryNumber + " · " + e.ModelName));

                CmbEquipment.ItemsSource = equipment;
                CmbEquipment.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(this, "Не удалось загрузить оборудование", DbError.Explain(ex));
            }
        }

        private Dictionary<int, int> LoadSlaMap()
        {
            var map = new Dictionary<int, int>();
            foreach (var c in CategoryRepository.LoadAll())
                map[c.CategoryId] = c.DefaultSlaHours;
            return map;
        }

        private void PopulateFields()
        {
            if (_isEdit)
            {
                TxtTitle.Text = _original.Title ?? string.Empty;
                TxtDescription.Text = _original.Description ?? string.Empty;
                TxtResolution.Text = _original.ResolutionComment ?? string.Empty;

                SelectByName(CmbStatus, _original.Status);
                SelectByName(CmbPriority, _original.Priority);

                var cat = _categories.FirstOrDefault(c => c.Id == _original.CategoryId);
                if (cat != null) CmbCategory.SelectedItem = cat;

                SelectById(CmbAssignee, _original.AssigneeId ?? 0);
                SelectById(CmbEquipment, _original.EquipmentId ?? 0);
                SelectById(CmbAuthor, _original.AuthorId);

                DpCreated.SelectedDate = _original.CreatedAt;
                DpDeadline.SelectedDate = _original.DeadlineAt;

                LoadHistory(_original.TicketId);
            }
            else
            {
                DpCreated.SelectedDate = DateTime.Now;
                if (_categories.Count > 0)
                {
                    CmbCategory.SelectedIndex = 0;
                    RecalcDeadline();
                }
                else
                {
                    DpDeadline.SelectedDate = DateTime.Now.AddHours(24);
                }
            }

            UpdateTitleCounter();
            UpdateSlaHint();
        }

        private static void SelectByName(ComboBox cb, string name)
        {
            if (cb.ItemsSource == null) return;
            var item = cb.Items.Cast<LookupItem>().FirstOrDefault(x => x.Name == name);
            if (item != null) cb.SelectedItem = item;
        }

        private static void SelectById(ComboBox cb, int id)
        {
            if (cb.ItemsSource == null) return;
            var item = cb.Items.Cast<LookupItem>().FirstOrDefault(x => x.Id == id);
            if (item != null) cb.SelectedItem = item;
        }

        private void LoadHistory(int ticketId)
        {
            try
            {
                var rows = AuditRepository.LoadForTicket(ticketId);
                HistoryList.ItemsSource = rows;
                HistoryEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch
            {
                HistoryEmpty.Visibility = Visibility.Visible;
            }
        }

        // =============================== РАСЧЁТ SLA ===============================

        private void OnCategoryChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateSlaHint();
            if (!_isEdit || _suppressDeadlineRecalc) RecalcDeadline();
        }

        private void OnCreatedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isEdit || _suppressDeadlineRecalc) RecalcDeadline();
        }

        private void OnRecalcDeadlineClick(object sender, RoutedEventArgs e)
        {
            RecalcDeadline();
        }

        /// <summary>DeadlineAt = CreatedAt + DefaultSlaHours выбранной категории.</summary>
        private void RecalcDeadline()
        {
            var cat = CmbCategory.SelectedItem as LookupItem;
            DateTime created = DpCreated.SelectedDate ?? DateTime.Now;

            if (cat == null)
            {
                DpDeadline.SelectedDate = created.AddHours(24);
                return;
            }

            int hours;
            if (!_slaByCategory.TryGetValue(cat.Id, out hours) || hours <= 0) hours = 24;

            _suppressDeadlineRecalc = true;
            DpDeadline.SelectedDate = created.AddHours(hours);
            _suppressDeadlineRecalc = false;
        }

        private void UpdateSlaHint()
        {
            var cat = CmbCategory.SelectedItem as LookupItem;
            if (cat == null)
            {
                TxtSlaHint.Text = "Норматив SLA будет рассчитан по категории";
                return;
            }

            int hours;
            if (!_slaByCategory.TryGetValue(cat.Id, out hours) || hours <= 0) hours = 24;

            TxtSlaHint.Text = "Норматив «" + cat.Name + "» — " + hours + " ч. " +
                              "Дедлайн рассчитывается автоматически.";
        }

        private void OnStatusChanged(object sender, SelectionChangedEventArgs e)
        {
            var status = (CmbStatus.SelectedItem as LookupItem)?.Name;
            bool needsResolution = status == "Решена" || status == "Закрыта";

            if (needsResolution && string.IsNullOrWhiteSpace(TxtResolution.Text))
                FooterHint.Text = "Для статусов «Решена» и «Закрыта» рекомендуется заполнить комментарий к решению.";
            else if (!string.IsNullOrWhiteSpace(FooterHint.Text) && FooterHint.Text.StartsWith("Для статусов"))
                FooterHint.Text = "Поля, отмеченные звёздочкой, обязательны для заполнения";
        }

        private void OnTitleChanged(object sender, TextChangedEventArgs e)
        {
            UpdateTitleCounter();
        }

        private void UpdateTitleCounter()
        {
            int len = (TxtTitle.Text ?? string.Empty).Length;
            LblTitleCount.Text = len + " / 150";
            LblTitleCount.Foreground = len > 140
                ? (Brush)FindResource("B.Warning")
                : (Brush)FindResource("B.TextMuted");
        }

        // =============================== СОХРАНЕНИЕ ===============================

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            HideError();

            string title = (TxtTitle.Text ?? string.Empty).Trim();
            string description = (TxtDescription.Text ?? string.Empty).Trim();

            if (title.Length == 0) { ShowError("Укажите тему заявки."); TxtTitle.Focus(); return; }
            if (title.Length > 150) { ShowError("Тема не должна превышать 150 символов."); TxtTitle.Focus(); return; }
            if (description.Length == 0) { ShowError("Опишите проблему в поле «Описание»."); TxtDescription.Focus(); return; }

            var category = CmbCategory.SelectedItem as LookupItem;
            if (category == null) { ShowError("Выберите категорию обращения."); CmbCategory.Focus(); return; }

            var status = (CmbStatus.SelectedItem as LookupItem)?.Name ?? "Новая";
            var priority = (CmbPriority.SelectedItem as LookupItem)?.Name ?? "Средний";

            var author = CmbAuthor.SelectedItem as LookupItem;
            int authorId = author != null && author.Id > 0 ? author.Id : AppSession.EmployeeId;

            var assignee = CmbAssignee.SelectedItem as LookupItem;
            int? assigneeId = assignee != null && assignee.Id > 0 ? assignee.Id : (int?)null;

            var equipment = CmbEquipment.SelectedItem as LookupItem;
            int? equipmentId = equipment != null && equipment.Id > 0 ? equipment.Id : (int?)null;

            DateTime createdAt = DpCreated.SelectedDate ?? DateTime.Now;

            DateTime deadline;
            if (DpDeadline.SelectedDate.HasValue)
            {
                deadline = DpDeadline.SelectedDate.Value.Date
                    .AddHours(createdAt.Hour)
                    .AddMinutes(createdAt.Minute);
                if (deadline <= createdAt) deadline = createdAt.AddHours(1);
            }
            else
            {
                int hours;
                if (!_slaByCategory.TryGetValue(category.Id, out hours) || hours <= 0) hours = 24;
                deadline = createdAt.AddHours(hours);
            }

            string resolution = (TxtResolution.Text ?? string.Empty).Trim();

            if ((status == "Решена" || status == "Закрыта") && resolution.Length == 0)
            {
                bool proceed = MessageDialog.Confirm(this, "Комментарий к решению не заполнен",
                    "Для закрывающих статусов рекомендуется указать, что именно было сделано.\n\n" +
                    "Продолжить сохранение без комментария?",
                    "Сохранить", "Вернуться", MessageDialog.DialogKind.Warning);
                if (!proceed) { TxtResolution.Focus(); return; }
            }

            var input = new TicketRepository.TicketInput
            {
                Title = title,
                Description = description,
                Status = status,
                Priority = priority,
                CreatedAt = createdAt,
                DeadlineAt = deadline,
                AuthorId = authorId,
                AssigneeId = assigneeId,
                CategoryId = category.Id,
                EquipmentId = equipmentId,
                ResolutionComment = resolution.Length > 0 ? resolution : null
            };

            BtnSave.IsEnabled = false;
            BtnSave.Content = "Сохранение…";

            try
            {
                if (_isEdit)
                    TicketRepository.Update(_original.TicketId, input, AppSession.EmployeeId);
                else
                    TicketRepository.Insert(input, AppSession.EmployeeId);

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
                BtnSave.Content = _isEdit ? "Сохранить изменения" : "Создать заявку";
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

