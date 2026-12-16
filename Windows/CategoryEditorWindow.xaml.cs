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
    public partial class CategoryEditorWindow : Window
    {
        private readonly CategoryRow _original;
        private readonly bool _isEdit;

        public CategoryEditorWindow(CategoryRow category)
        {
            InitializeComponent();
            WindowLayout.FitToScreen(this);

            _original = category;
            _isEdit = category != null;

            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
                {
                    try { DragMove(); } catch { }
                }
            };

            if (_isEdit)
            {
                HeaderTitle.Text = "Категория «" + _original.CategoryName + "»";
                HeaderIcon.Data = (Geometry)FindResource("I.Edit");
                BtnSave.Content = "Сохранить изменения";

                TxtName.Text = _original.CategoryName;
                TxtSla.Text = _original.DefaultSlaHours.ToString();
                TxtHint.Text = "Категория используется в " + _original.TicketsCount + " заявк. " +
                               "Изменение норматива не пересчитывает дедлайны существующих заявок.";
            }
            else
            {
                TxtSla.Text = "24";
            }

            Loaded += (s, e) => TxtName.Focus();
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            HideError();

            string name = (TxtName.Text ?? string.Empty).Trim();
            string slaText = (TxtSla.Text ?? string.Empty).Trim();

            if (name.Length == 0)
            {
                ShowError("Укажите название категории.");
                TxtName.Focus();
                return;
            }
            if (name.Length > 100)
            {
                ShowError("Название не должно превышать 100 символов.");
                TxtName.Focus();
                return;
            }

            int sla;
            if (!int.TryParse(slaText, out sla) || sla <= 0)
            {
                ShowError("Норматив SLA должен быть целым числом больше нуля.");
                TxtSla.Focus();
                return;
            }
            if (sla > 8760)
            {
                ShowError("Норматив SLA не может превышать 8760 часов (один год).");
                TxtSla.Focus();
                return;
            }

            BtnSave.IsEnabled = false;
            BtnSave.Content = "Сохранение…";

            try
            {
                if (_isEdit)
                    CategoryRepository.Update(_original.CategoryId, name, sla);
                else
                    CategoryRepository.Insert(name, sla);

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


