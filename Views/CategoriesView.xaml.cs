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
    public partial class CategoriesView : UserControl, IRefreshableView
    {
        private readonly MainWindow _host;

        private List<CategoryRow> _all = new List<CategoryRow>();
        private List<CategoryRow> _filtered = new List<CategoryRow>();
        private bool _filtersReady = true;

        public bool NeedsRefresh { get; set; }

        public CategoriesView(MainWindow host)
        {
            InitializeComponent();
            _host = host;

            bool canManage = AppSession.CanManageCategories;
            BtnCreate.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
            BtnEdit.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
            BtnDelete.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;

            if (!canManage)
                FooterInfo.Text = "Режим просмотра: изменение справочника доступно администратору.";

            Loaded += (s, e) =>
            {
                if (_all.Count == 0) Reload();
            };
        }

        public void Reload()
        {
            try
            {
                _all = CategoryRepository.LoadAll();

                int total = _all.Sum(c => c.TicketsCount);
                foreach (var c in _all)
                    c.SharePercent = total > 0 ? c.TicketsCount * 100.0 / total : 0;

                ApplyFilters();
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(Window.GetWindow(this), "Не удалось загрузить категории",
                    DbError.Explain(ex));
            }
        }

        private void ApplyFilters()
        {
            IEnumerable<CategoryRow> q = _all;

            string search = (TxtSearch.Text ?? string.Empty).Trim();
            if (search.Length > 0)
                q = q.Where(c => !string.IsNullOrEmpty(c.CategoryName) &&
                                 c.CategoryName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);

            _filtered = q.ToList();

            Grid.ItemsSource = _filtered;
            CountLabel.Text = _filtered.Count + " из " + _all.Count + " категорий";

            bool empty = _filtered.Count == 0;
            EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            Grid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

            FooterInfo.Text = "Категорий: " + _all.Count +
                              "   ·   заявок по ним: " + _all.Sum(c => c.TicketsCount);

            UpdateButtons();
        }

        private void OnFilterChanged(object sender, TextChangedEventArgs e)
        {
            if (!_filtersReady) return;
            ApplyFilters();
        }

        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            Reload();
            _host.ShowToast("Справочник обновлён", "Категории и нормативы SLA перечитаны из БД.", true);
        }

        private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool hasSelection = Grid.SelectedItem != null;
            bool canManage = AppSession.CanManageCategories;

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
            if (!AppSession.CanManageCategories) { Deny(); return; }

            var editor = new CategoryEditorWindow(null) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Категория добавлена", "Новая категория обращений сохранена.", true);
            }
        }

        private void OnEditClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageCategories) { Deny(); return; }

            var row = Grid.SelectedItem as CategoryRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Категория не выбрана",
                    "Выберите категорию в таблице.");
                return;
            }

            var editor = new CategoryEditorWindow(row) { Owner = Window.GetWindow(this) };
            if (editor.ShowDialog() == true)
            {
                Reload();
                _host.ShowToast("Категория обновлена", "Изменения норматива SLA сохранены.", true);
            }
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (!AppSession.CanManageCategories) { Deny(); return; }

            var row = Grid.SelectedItem as CategoryRow;
            if (row == null)
            {
                MessageDialog.ShowInfo(Window.GetWindow(this), "Категория не выбрана",
                    "Выберите категорию для удаления.");
                return;
            }

            if (row.TicketsCount > 0)
            {
                MessageDialog.ShowWarning(Window.GetWindow(this), "Удаление невозможно",
                    "Категория «" + row.CategoryName + "» используется в " + row.TicketsCount +
                    " заявк. Ограничение внешнего ключа FK_Tickets_Category не позволит её удалить.\n\n" +
                    "Сначала переназначьте категорию у связанных заявок.");
                return;
            }

            bool ok = MessageDialog.Confirm(Window.GetWindow(this), "Удалить категорию?",
                "Категория «" + row.CategoryName + "» будет удалена из справочника.",
                "Удалить", "Отмена", MessageDialog.DialogKind.Warning);

            if (!ok) return;

            bool done = _host.SafeRun(() => CategoryRepository.Delete(row.CategoryId),
                                      "Не удалось удалить категорию");
            if (done)
            {
                Reload();
                _host.ShowToast("Категория удалена", "Запись удалена из справочника.", true);
            }
        }

        private void Deny()
        {
            MessageDialog.ShowWarning(Window.GetWindow(this), "Доступ ограничен",
                "Изменение справочника категорий доступно только системному администратору.");
        }
    }
}
