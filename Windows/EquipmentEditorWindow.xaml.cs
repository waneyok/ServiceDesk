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
    public partial class EquipmentEditorWindow : Window
    {
        private readonly EquipmentRow _original;
        private readonly bool _isEdit;

        private static readonly string[] Statuses = { "В работе", "На складе", "В ремонте", "Списано" };

        public EquipmentEditorWindow(EquipmentRow equipment)
        {
            InitializeComponent();
            WindowLayout.FitToScreen(this);

            _original = equipment;
            _isEdit = equipment != null;

            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
                {
                    try { DragMove(); } catch { }
                }
            };

            if (_isEdit)
            {
                HeaderTitle.Text = "Оборудование " + _original.InventoryNumber;
                HeaderSub.Text = "Редактирование инвентарной записи";
                HeaderIcon.Data = (Geometry)FindResource("I.Edit");
                BtnSave.Content = "Сохранить изменения";
            }

            LoadLookups();
            PopulateFields();

            Loaded += (s, e) => TxtInventory.Focus();
        }

        private void LoadLookups()
        {
            // Статусы (строго по CHECK-ограничению)
            CmbStatus.ItemsSource = Statuses.Select(s => new LookupItem(0, s)).ToList();
            CmbStatus.DisplayMemberPath = "Name";
            CmbStatus.SelectedIndex = 0;

            // Типы оборудования (справочник из существующих записей + свободный ввод)
            var types = new List<string>
            {
                "Рабочая станция", "Ноутбук", "Монитор 24\"", "МФУ лазерное", "Принтер",
                "Коммутатор L2", "Маршрутизатор", "ИБП", "Сервер", "Телефон IP", "Сканер"
            };

            try
            {
                foreach (var t in EquipmentRepository.LoadTypes())
                    if (!string.IsNullOrWhiteSpace(t) && !types.Contains(t))
                        types.Add(t);
            }
            catch { }

            CmbType.ItemsSource = types;

            // Сотрудники
            try
            {
                var employees = new List<LookupItem> { new LookupItem(0, "— Не закреплено —") };
                employees.AddRange(EmployeeRepository.LoadAssignableEmployees());
                CmbEmployee.ItemsSource = employees;
                CmbEmployee.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(this, "Не удалось загрузить сотрудников", DbError.Explain(ex));
            }
        }

        private void PopulateFields()
        {
            if (_isEdit)
            {
                TxtInventory.Text = _original.InventoryNumber;
                TxtSerial.Text = _original.SerialNumber ?? string.Empty;
                CmbType.Text = _original.EquipmentType ?? string.Empty;
                TxtModel.Text = _original.ModelName ?? string.Empty;
                TxtLocation.Text = _original.Location ?? string.Empty;
                TxtNotes.Text = _original.Notes ?? string.Empty;

                var statusItem = CmbStatus.Items.Cast<LookupItem>()
                    .FirstOrDefault(x => x.Name == _original.Status);
                if (statusItem != null) CmbStatus.SelectedItem = statusItem;

                var emp = CmbEmployee.Items.Cast<LookupItem>()
                    .FirstOrDefault(x => x.Id == (_original.AssignedToEmployeeId ?? 0));
                if (emp != null) CmbEmployee.SelectedItem = emp;

                DpPurchase.SelectedDate = _original.PurchaseDate;
                DpWarranty.SelectedDate = _original.WarrantyUntil;
            }
            else
            {
                DpPurchase.SelectedDate = DateTime.Today;
                DpWarranty.SelectedDate = DateTime.Today.AddYears(3);
            }
        }

        private void OnStatusChanged(object sender, SelectionChangedEventArgs e)
        {
            // Оборудование со статусом «На складе» не может быть закреплено.
            var status = (CmbStatus.SelectedItem as LookupItem)?.Name;
            if (status == "На складе" || status == "Списано")
            {
                if (CmbEmployee.Items.Count > 0) CmbEmployee.SelectedIndex = 0;
                CmbEmployee.IsEnabled = false;
            }
            else
            {
                CmbEmployee.IsEnabled = true;
            }
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            HideError();

            string inventory = (TxtInventory.Text ?? string.Empty).Trim();
            string type = (CmbType.Text ?? string.Empty).Trim();
            string model = (TxtModel.Text ?? string.Empty).Trim();

            if (inventory.Length == 0) { ShowError("Укажите инвентарный номер."); TxtInventory.Focus(); return; }
            if (inventory.Length > 30) { ShowError("Инвентарный номер не должен превышать 30 символов."); return; }
            if (type.Length == 0) { ShowError("Укажите тип оборудования."); CmbType.Focus(); return; }
            if (type.Length > 60) { ShowError("Тип оборудования не должен превышать 60 символов."); return; }
            if (model.Length == 0) { ShowError("Укажите модель оборудования."); TxtModel.Focus(); return; }
            if (model.Length > 120) { ShowError("Модель не должна превышать 120 символов."); return; }

            var status = (CmbStatus.SelectedItem as LookupItem)?.Name ?? "На складе";

            var emp = CmbEmployee.SelectedItem as LookupItem;
            int? employeeId = emp != null && emp.Id > 0 ? emp.Id : (int?)null;

            if (employeeId.HasValue && (status == "На складе" || status == "Списано"))
            {
                ShowError("Оборудование в статусе «" + status + "» не может быть закреплено за сотрудником.");
                return;
            }

            if (DpPurchase.SelectedDate.HasValue && DpWarranty.SelectedDate.HasValue &&
                DpWarranty.SelectedDate.Value < DpPurchase.SelectedDate.Value)
            {
                ShowError("Дата окончания гарантии не может быть раньше даты покупки.");
                return;
            }

            string serial = (TxtSerial.Text ?? string.Empty).Trim();
            string location = (TxtLocation.Text ?? string.Empty).Trim();
            string notes = (TxtNotes.Text ?? string.Empty).Trim();

            BtnSave.IsEnabled = false;
            BtnSave.Content = "Сохранение…";

            try
            {
                if (_isEdit)
                {
                    EquipmentRepository.Update(_original.EquipmentId, inventory, type, model, serial,
                        status, employeeId, location, DpPurchase.SelectedDate, DpWarranty.SelectedDate, notes);
                }
                else
                {
                    EquipmentRepository.Insert(inventory, type, model, serial, status, employeeId,
                        location, DpPurchase.SelectedDate, DpWarranty.SelectedDate, notes);
                }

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

