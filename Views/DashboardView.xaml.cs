using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;
using ServiceDesk.Windows;

namespace ServiceDesk.Views
{
    public partial class DashboardView : UserControl, IRefreshableView
    {
        private readonly MainWindow _host;
        private readonly DispatcherTimer _autoRefresh;

        private DashboardStats _stats;
        private List<TicketRow> _urgent = new List<TicketRow>();

        public bool NeedsRefresh { get; set; }

        public DashboardView(MainWindow host)
        {
            InitializeComponent();
            _host = host;

            _autoRefresh = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
            _autoRefresh.Tick += (s, e) => SilentReload();
            _autoRefresh.Start();

            Unloaded += (s, e) => _autoRefresh.Stop();
            Loaded += (s, e) =>
            {
                _autoRefresh.Start();
                if (_stats == null) Reload();
            };

            GreetingText.Text = Greeting();
            GreetingSub.Text = "Сводная картина по заявкам, инвентарю и срокам SLA на " +
                               DateTime.Now.ToString("dd MMMM yyyy, HH:mm") + ".";

            BtnGoAudit.Visibility = AppSession.CanViewAudit ? Visibility.Visible : Visibility.Collapsed;

            // Рядовой сотрудник не имеет доступа к журналу аудита —
            // скрываем панель, расширяя блок срочных заявок на всю ширину.
            if (!AppSession.CanViewAudit)
            {
                AuditPanel.Visibility = Visibility.Collapsed;
                var grid = AuditPanel.Parent as System.Windows.Controls.Grid;
                if (grid != null && grid.ColumnDefinitions.Count >= 2)
                {
                    grid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                    grid.ColumnDefinitions[1].Width = new GridLength(0);
                }
            }

            PreviewKeyDown += OnPreviewKeyDown;
        }

        private string Greeting()
        {
            int h = DateTime.Now.Hour;
            string part = h < 6 ? "Доброй ночи" : h < 12 ? "Доброе утро" : h < 18 ? "Добрый день" : "Добрый вечер";
            return part + ", " + (AppSession.FullName ?? "коллега") + "!";
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && AnalyticsOverlay.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                HideOverlay();
            }
        }

        // =============================== ЗАГРУЗКА ===============================

        public void Reload()
        {
            LoadData(showErrors: true);
        }

        private void LoadData(bool showErrors)
        {
            try
            {
                if (AppSession.CanViewAllTickets)
                {
                    _stats = DashboardRepository.Load();
                    _urgent = TicketRepository.LoadCriticalAndOverdue(6);
                }
                else
                {
                    // Роль «Сотрудник офиса»: статистика только по своим заявкам.
                    _stats = DashboardRepository.LoadForAuthor(AppSession.EmployeeId);
                    _urgent = TicketRepository
                        .LoadForUser(AppSession.EmployeeId)
                        .Where(t => !t.IsClosed && (t.IsOverdue || t.Priority == "Критический"))
                        .OrderByDescending(t => t.IsOverdue)
                        .ThenBy(t => t.DeadlineAt)
                        .Take(6)
                        .ToList();
                }

                RenderTiles();
                RenderTicketBars();
                RenderEquipmentBars();
                RenderUrgent();
                RenderAudit();
                RenderOverlay();
                _host?.SetAlertState((_stats.OverdueTickets + _stats.CriticalTickets) > 0);

                GreetingSub.Text = (AppSession.CanViewAllTickets
                    ? "Сводная картина по заявкам, инвентарю и срокам SLA на "
                    : "Статистика по вашим обращениям в поддержку на ") +
                    DateTime.Now.ToString("dd MMMM yyyy, HH:mm") + ".";
            }
            catch (Exception ex)
            {
                if (!showErrors) return;

                MessageDialog.ShowError(Window.GetWindow(this), "Не удалось загрузить дашборд",
                    DbError.Explain(ex));
            }
        }

        /// <summary>Тихое автообновление по таймеру — без модальных окон об ошибках.</summary>
        private void SilentReload()
        {
            LoadData(showErrors: false);
        }

        // =============================== ПЛИТКИ ===============================

        private void RenderTiles()
        {
            var s = _stats;
            var tiles = new List<StatTile>
            {
                new StatTile
                {
                    Title = "ВСЕГО ЗАЯВОК", Value = s.TotalTickets.ToString(),
                    Hint = s.OpenTickets + " в работе · " + s.ResolvedOrClosed + " исполнено",
                    IconKey = "I.Ticket",
                    Accent = Brush("B.Brand"), AccentSoft = Brush("B.BrandSoft")
                },
                new StatTile
                {
                    Title = "НОВЫЕ", Value = s.NewTickets.ToString(),
                    Hint = s.UnassignedTickets + " без исполнителя",
                    IconKey = "I.Bell",
                    Accent = Brush("B.Info"), AccentSoft = Brush("B.InfoSoft")
                },
                new StatTile
                {
                    Title = "ПРОСРОЧЕНО SLA", Value = s.OverdueTickets.ToString(),
                    Hint = s.CriticalTickets + " критических заявок",
                    IconKey = "I.Warning",
                    Accent = Brush("B.Danger"), AccentSoft = Brush("B.DangerSoft")
                },
                new StatTile
                {
                    Title = "ТЕХНИКА", Value = s.TotalEquipment.ToString(),
                    Hint = s.EquipmentInUse + " в работе · " + s.EquipmentInStock + " на складе",
                    IconKey = "I.Equipment",
                    Accent = Brush("B.Accent"), AccentSoft = Brush("B.AccentSoft")
                }
            };

            TilesControl.ItemsSource = tiles;
        }

        // =============================== ДИАГРАММЫ ===============================

        private void RenderTicketBars()
        {
            var s = _stats;
            TxtTicketsTotal.Text = s.TotalTickets + " заявок";

            StatusBars.ItemsSource = BuildBars(s.ByStatus, "Status");
            PriorityBars.ItemsSource = BuildBars(s.ByPriority, "Priority");
            CategoryBars.ItemsSource = BuildBars(s.ByCategory, "Brand", top: 5);
        }

        private List<BarItem> BuildBars(IEnumerable<KeyValuePair<string, int>> data, string palette, int top = 0)
        {
            var list = data.ToList();
            int total = list.Sum(x => x.Value);
            if (total <= 0) total = 1;

            if (top > 0 && list.Count > top)
                list = list.Take(top).ToList();

            var result = new List<BarItem>();
            foreach (var kv in list)
            {
                Brush fill, soft;
                ResolvePalette(palette, kv.Key, out fill, out soft);

                result.Add(new BarItem
                {
                    Label = kv.Key,
                    Value = kv.Value,
                    Percent = kv.Value * 100.0 / total,
                    Fill = fill,
                    FillSoft = soft
                });
            }

            if (result.Count == 0)
                result.Add(new BarItem
                {
                    Label = "Нет данных", Value = 0, Percent = 0,
                    Fill = Brush("B.TextMuted"), FillSoft = Brush("B.NeutralSoft")
                });

            return result;
        }

        private void ResolvePalette(string palette, string key, out Brush fill, out Brush soft)
        {
            switch (palette)
            {
                case "Status":
                    switch (key)
                    {
                        case "Новая": fill = Brush("B.Info"); soft = Brush("B.InfoSoft"); return;
                        case "В работе": fill = Brush("B.Brand"); soft = Brush("B.BrandSoft"); return;
                        case "Ожидает": fill = Brush("B.Warning"); soft = Brush("B.WarningSoft"); return;
                        case "Решена": fill = Brush("B.Success"); soft = Brush("B.SuccessSoft"); return;
                        case "Закрыта": fill = Brush("B.TextMuted"); soft = Brush("B.NeutralSoft"); return;
                    }
                    break;

                case "Priority":
                    switch (key)
                    {
                        case "Критический": fill = Brush("B.Danger"); soft = Brush("B.DangerSoft"); return;
                        case "Высокий": fill = Brush("B.Accent"); soft = Brush("B.AccentSoft"); return;
                        case "Средний": fill = Brush("B.Warning"); soft = Brush("B.WarningSoft"); return;
                        case "Низкий": fill = Brush("B.Success"); soft = Brush("B.SuccessSoft"); return;
                    }
                    break;

                case "Brand":
                    fill = Brush("B.Brand"); soft = Brush("B.BrandSoft"); return;
            }

            fill = Brush("B.TextMuted");
            soft = Brush("B.NeutralSoft");
        }

        private void RenderEquipmentBars()
        {
            var s = _stats;
            TxtEquipmentTotal.Text = s.TotalEquipment + " ед.";

            var list = new List<EquipmentBar>
            {
                new EquipmentBar { Label = "В работе", Count = s.EquipmentInUse,
                                   Percent = s.EquipmentPercent(s.EquipmentInUse),
                                   Fill = Brush("B.Success"), FillSoft = Brush("B.SuccessSoft") },
                new EquipmentBar { Label = "На складе", Count = s.EquipmentInStock,
                                   Percent = s.EquipmentPercent(s.EquipmentInStock),
                                   Fill = Brush("B.Info"), FillSoft = Brush("B.InfoSoft") },
                new EquipmentBar { Label = "В ремонте", Count = s.EquipmentInRepair,
                                   Percent = s.EquipmentPercent(s.EquipmentInRepair),
                                   Fill = Brush("B.Warning"), FillSoft = Brush("B.WarningSoft") },
                new EquipmentBar { Label = "Списано", Count = s.EquipmentWrittenOff,
                                   Percent = s.EquipmentPercent(s.EquipmentWrittenOff),
                                   Fill = Brush("B.Danger"), FillSoft = Brush("B.DangerSoft") }
            };

            EquipmentBars.ItemsSource = list;

            TxtSlaPercent.Text = s.SlaCompliancePercent + "%";
            TxtSlaPercent.Foreground = s.SlaCompliancePercent >= 80 ? Brush("B.Success")
                                    : s.SlaCompliancePercent >= 50 ? Brush("B.Warning")
                                    : Brush("B.Danger");
            TxtSlaHint.Text = "исполнено в срок\nиз " + (s.ClosedOnTime + s.ClosedOverdue) + " закрытых";

            TxtEmployees.Text = s.ActiveEmployees + " / " + s.TotalEmployees;
        }

        // =============================== СРОЧНЫЕ ===============================

        private void RenderUrgent()
        {
            UrgentList.ItemsSource = _urgent;
            UrgentEmpty.Visibility = _urgent.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnUrgentTicketClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null || btn.Tag == null) return;
            _host.OpenTicketFromDashboard(Convert.ToInt32(btn.Tag));
        }

        private void OnGoTicketsClick(object sender, RoutedEventArgs e)
        {
            _host.NavigateToSection("tickets");
        }

        // =============================== АУДИТ ===============================

        private void RenderAudit()
        {
            if (!AppSession.CanViewAudit)
            {
                AuditFeed.ItemsSource = null;
                AuditEmpty.Text = "Журнал аудита доступен администраторам и руководителям.";
                AuditEmpty.Visibility = Visibility.Visible;
                return;
            }

            List<AuditRow> rows;
            try
            {
                rows = AuditRepository.LoadRecent(6);
            }
            catch
            {
                rows = new List<AuditRow>();
            }

            AuditFeed.ItemsSource = rows;
            AuditEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnGoAuditClick(object sender, RoutedEventArgs e)
        {
            _host.NavigateToSection("audit");
        }

        // =============================== ОВЕРЛЕЙ ===============================

        private void OnOpenOverlayClick(object sender, RoutedEventArgs e)
        {
            ShowOverlay();
        }

        /// <summary>Служебный вызов для диагностического рендера скриншотов.</summary>
        internal void OpenAnalyticsForDiagnostics()
        {
            ShowOverlay();
        }

        internal void CloseAnalyticsForDiagnostics()
        {
            HideOverlay();
        }

        private void OnCloseOverlayClick(object sender, RoutedEventArgs e)
        {
            HideOverlay();
        }

        private void ShowOverlay()
        {
            RenderOverlay();
            AnalyticsOverlay.Visibility = Visibility.Visible;
            AnalyticsOverlay.Opacity = 0;

            var fade = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160));
            AnalyticsOverlay.BeginAnimation(OpacityProperty, fade);
            AnalyticsOverlay.Focus();
        }

        private void HideOverlay()
        {
            AnalyticsOverlay.Visibility = Visibility.Collapsed;
        }

        private void RenderOverlay()
        {
            if (_stats == null) return;
            var s = _stats;

            var tiles = new List<StatTile>
            {
                new StatTile { Title = "В РАБОТЕ", Value = s.InProgressTickets.ToString(),
                               Hint = "заявок в обработке", IconKey = "I.Ticket",
                               Accent = Brush("B.Brand"), AccentSoft = Brush("B.BrandSoft") },
                new StatTile { Title = "ОЖИДАЮТ", Value = s.WaitingTickets.ToString(),
                               Hint = "требуют реакции", IconKey = "I.Clock",
                               Accent = Brush("B.Warning"), AccentSoft = Brush("B.WarningSoft") },
                new StatTile { Title = "РЕШЕНО / ЗАКРЫТО", Value = s.ResolvedOrClosed.ToString(),
                               Hint = "исполненных обращений", IconKey = "I.Check",
                               Accent = Brush("B.Success"), AccentSoft = Brush("B.SuccessSoft") },
                new StatTile { Title = "ПРОСРОЧЕНО", Value = s.OverdueTickets.ToString(),
                               Hint = "нарушен SLA", IconKey = "I.Warning",
                               Accent = Brush("B.Danger"), AccentSoft = Brush("B.DangerSoft") },
                new StatTile { Title = "БЕЗ ИСПОЛНИТЕЛЯ", Value = s.UnassignedTickets.ToString(),
                               Hint = "не назначены", IconKey = "I.User",
                               Accent = Brush("B.Accent"), AccentSoft = Brush("B.AccentSoft") },
                new StatTile { Title = "СОБЛЮДЕНИЕ SLA", Value = s.SlaCompliancePercent + "%",
                               Hint = "от закрытых заявок", IconKey = "I.Chart",
                               Accent = Brush("B.Info"), AccentSoft = Brush("B.InfoSoft") }
            };

            OverlayTiles.ItemsSource = tiles;
            OverlayCategories.ItemsSource = BuildBars(s.ByCategory, "Brand");
            OverlayDynamics.ItemsSource = BuildBars(s.TicketsPerDay, "Brand");
            OverlayEquipment.ItemsSource = BuildBars(s.EquipmentByType, "Brand");
            OverlayTimestamp.Text = "Данные на " + DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss");
        }

        // =============================== ПРОЧЕЕ ===============================

        private void OnExportCsvClick(object sender, RoutedEventArgs e)
        {
            if (_stats == null)
            {
                _host.ShowToast("Нет данных", "Дождитесь загрузки статистики перед экспортом.", false);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Экспорт сводного отчёта ServiceDesk",
                Filter = "CSV (разделитель — точка с запятой)|*.csv",
                FileName = "ServiceDesk_Report_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("Раздел;Показатель;Значение");
                sb.AppendLine($"Заявки;Всего;{_stats.TotalTickets}");
                sb.AppendLine($"Заявки;Новые;{_stats.NewTickets}");
                sb.AppendLine($"Заявки;В работе;{_stats.InProgressTickets}");
                sb.AppendLine($"Заявки;Ожидает;{_stats.WaitingTickets}");
                sb.AppendLine($"Заявки;Решена;{_stats.ResolvedTickets}");
                sb.AppendLine($"Заявки;Закрыта;{_stats.ClosedTickets}");
                sb.AppendLine($"Заявки;Просрочено (SLA);{_stats.OverdueTickets}");
                sb.AppendLine($"Заявки;Критический приоритет;{_stats.CriticalTickets}");
                sb.AppendLine($"Заявки;Без исполнителя;{_stats.UnassignedTickets}");
                sb.AppendLine($"SLA;Исполнено в срок;{_stats.ClosedOnTime}");
                sb.AppendLine($"SLA;Исполнено с нарушением;{_stats.ClosedOverdue}");
                sb.AppendLine($"SLA;Соблюдение SLA (%);{_stats.SlaCompliancePercent}");
                sb.AppendLine($"Инвентарь;Всего единиц;{_stats.TotalEquipment}");
                sb.AppendLine($"Инвентарь;В работе;{_stats.EquipmentInUse}");
                sb.AppendLine($"Инвентарь;На складе;{_stats.EquipmentInStock}");
                sb.AppendLine($"Инвентарь;В ремонте;{_stats.EquipmentInRepair}");
                sb.AppendLine($"Инвентарь;Списано;{_stats.EquipmentWrittenOff}");
                sb.AppendLine($"Сотрудники;Всего;{_stats.TotalEmployees}");
                sb.AppendLine($"Сотрудники;Активных;{_stats.ActiveEmployees}");

                foreach (var kv in _stats.ByCategory)
                    sb.AppendLine($"Категории;{kv.Key};{kv.Value}");

                System.IO.File.WriteAllText(dlg.FileName, sb.ToString(), new System.Text.UTF8Encoding(true));
                _host.ShowToast("Отчёт сохранён", System.IO.Path.GetFileName(dlg.FileName), true);
            }
            catch (Exception ex)
            {
                _host.ShowToast("Ошибка экспорта", ex.Message, false);
            }
        }

        private void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            Reload();
            _host.ShowToast("Дашборд обновлён", "Статистика и лента аудита перечитаны из БД.", true);
        }

        private Brush Brush(string key)
        {
            var res = TryFindResource(key) ?? Application.Current.TryFindResource(key);
            return res as Brush ?? Brushes.Gray;
        }
    }
}
