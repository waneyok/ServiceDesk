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
    public partial class EmployeeEditorWindow : Window
    {
        private readonly EmployeeRow _original;
        private readonly bool _isEdit;

        /// <summary>Текущий сохранённый хеш (для режима редактирования).</summary>
        private string _currentHash;

        public EmployeeEditorWindow(EmployeeRow employee)
        {
            InitializeComponent();
            WindowLayout.FitToScreen(this);

            _original = employee;
            _isEdit = employee != null;

            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
                {
                    try { DragMove(); } catch { }
                }
            };

            if (_isEdit)
            {
                HeaderTitle.Text = "Сотрудник " + _original.FullName;
                HeaderSub.Text = "Редактирование учётной записи и прав доступа";
                HeaderIcon.Data = (Geometry)FindResource("I.Edit");
                BtnSave.Content = "Сохранить изменения";
            }

            LoadRoles();
            PopulateFields();

            Loaded += (s, e) => TxtFullName.Focus();
        }

        private void LoadRoles()
        {
            try
            {
                var roles = RoleRepository.LoadLookup();
                CmbRole.ItemsSource = roles;
                CmbRole.DisplayMemberPath = "Name";

                if (roles.Count > 0) CmbRole.SelectedIndex = roles.Count > 2 ? 2 : 0;
            }
            catch (Exception ex)
            {
                MessageDialog.ShowError(this, "Не удалось загрузить роли", DbError.Explain(ex));
            }
        }

        private void PopulateFields()
        {
            if (_isEdit)
            {
                TxtFullName.Text = _original.FullName;
                TxtDepartment.Text = _original.Department;
                TxtPosition.Text = _original.Position;
                TxtOffice.Text = _original.OfficeRoom ?? string.Empty;
                TxtPhone.Text = _original.PhoneInternal ?? string.Empty;
                TxtEmail.Text = _original.Email ?? string.Empty;
                TxtLogin.Text = _original.Login;
                ChkActive.IsChecked = _original.IsActive;

                _currentHash = _original.PasswordHash;

                var role = (CmbRole.ItemsSource as List<LookupItem>)?
                    .FirstOrDefault(r => r.Id == _original.RoleId);
                if (role != null) CmbRole.SelectedItem = role;

                // Пароль при редактировании не обязателен.
                LblPassword.Inlines.Clear();
                LblPassword.Inlines.Add(new System.Windows.Documents.Run("Новый пароль"));
                LblPassword.Inlines.Add(new System.Windows.Documents.Run(" (оставьте пустым, чтобы не менять)")
                {
                    Foreground = (Brush)FindResource("B.TextMuted"),
                    FontWeight = FontWeights.Normal
                });

                TxtHashHint.Text = "Текущий хеш: " + ShortHash(_currentHash);
            }
            else
            {
                LblPassword.Inlines.Clear();
                LblPassword.Inlines.Add(new System.Windows.Documents.Run("Пароль"));
                LblPassword.Inlines.Add(new System.Windows.Documents.Run(" *")
                {
                    Foreground = (Brush)FindResource("B.Danger")
                });
            }
        }

        private static string ShortHash(string hash)
        {
            if (string.IsNullOrWhiteSpace(hash)) return "—";
            if (hash.Length <= 20) return hash;
            return hash.Substring(0, 10) + "…" + hash.Substring(hash.Length - 6);
        }

        private void OnRevealClick(object sender, RoutedEventArgs e)
        {
            if (TxtPasswordPlain.Visibility != Visibility.Visible)
            {
                TxtPasswordPlain.Text = TxtPassword.Password;
                TxtPasswordPlain.Visibility = Visibility.Visible;
                TxtPassword.Visibility = Visibility.Collapsed;
                TxtPasswordPlain.Focus();
                TxtPasswordPlain.CaretIndex = TxtPasswordPlain.Text.Length;
            }
            else
            {
                TxtPassword.Password = TxtPasswordPlain.Text;
                TxtPassword.Visibility = Visibility.Visible;
                TxtPasswordPlain.Visibility = Visibility.Collapsed;
                TxtPassword.Focus();
            }
        }

        private string CurrentPassword
        {
            get
            {
                return TxtPasswordPlain.Visibility == Visibility.Visible
                    ? TxtPasswordPlain.Text
                    : TxtPassword.Password;
            }
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            HideError();

            string fullName = (TxtFullName.Text ?? string.Empty).Trim();
            string department = (TxtDepartment.Text ?? string.Empty).Trim();
            string position = (TxtPosition.Text ?? string.Empty).Trim();
            string login = (TxtLogin.Text ?? string.Empty).Trim();
            string password = CurrentPassword ?? string.Empty;

            if (fullName.Length == 0) { ShowError("Укажите ФИО сотрудника."); TxtFullName.Focus(); return; }
            if (fullName.Length > 120) { ShowError("ФИО не должно превышать 120 символов."); return; }
            if (department.Length == 0) { ShowError("Укажите подразделение."); TxtDepartment.Focus(); return; }
            if (department.Length > 100) { ShowError("Подразделение не должно превышать 100 символов."); return; }
            if (position.Length == 0) { ShowError("Укажите должность."); TxtPosition.Focus(); return; }
            if (position.Length > 100) { ShowError("Должность не должна превышать 100 символов."); return; }
            if (login.Length == 0) { ShowError("Укажите логин."); TxtLogin.Focus(); return; }
            if (login.Length > 50) { ShowError("Логин не должен превышать 50 символов."); return; }
            if (login.IndexOf(' ') >= 0) { ShowError("Логин не должен содержать пробелов."); TxtLogin.Focus(); return; }

            var role = CmbRole.SelectedItem as LookupItem;
            if (role == null) { ShowError("Выберите роль пользователя."); CmbRole.Focus(); return; }

            string office = (TxtOffice.Text ?? string.Empty).Trim();
            string phone = (TxtPhone.Text ?? string.Empty).Trim();
            string email = (TxtEmail.Text ?? string.Empty).Trim();

            if (office.Length > 20) { ShowError("Кабинет не должен превышать 20 символов."); return; }
            if (phone.Length > 20) { ShowError("Телефон не должен превышать 20 символов."); return; }
            if (email.Length > 100) { ShowError("Почта не должна превышать 100 символов."); return; }
            if (email.Length > 0 && (email.IndexOf('@') <= 0 || email.IndexOf('.') < 0))
            {
                ShowError("Укажите корректный адрес электронной почты.");
                TxtEmail.Focus();
                return;
            }

            if (!_isEdit && password.Length == 0)
            {
                ShowError("Задайте пароль для новой учётной записи.");
                TxtPassword.Focus();
                return;
            }

            if (password.Length > 0 && password.Length < 6)
            {
                ShowError("Пароль должен содержать не менее 6 символов.");
                TxtPassword.Focus();
                return;
            }

            // Уникальность логина проверяем заранее — для понятного сообщения.
            try
            {
                int excludeId = _isEdit ? _original.EmployeeId : 0;
                if (EmployeeRepository.LoginExists(login, excludeId))
                {
                    ShowError("Логин «" + login + "» уже занят другим сотрудником. Укажите другой.");
                    TxtLogin.Focus();
                    return;
                }
            }
            catch (Exception ex)
            {
                ShowError(DbError.Explain(ex));
                return;
            }

            // Хеширование пароля в SHA-256 (нижний регистр, 64 символа).
            string hash;
            if (password.Length > 0)
            {
                hash = Crypto.Sha256Hex(password);
            }
            else
            {
                hash = _currentHash;
            }

            if (string.IsNullOrWhiteSpace(hash) || !Crypto.LooksLikeHash(hash))
            {
                ShowError("Не удалось сформировать корректный хеш пароля. Задайте пароль заново.");
                return;
            }

            bool isActive = ChkActive.IsChecked == true;

            BtnSave.IsEnabled = false;
            BtnSave.Content = "Сохранение…";

            try
            {
                if (_isEdit)
                {
                    EmployeeRepository.Update(_original.EmployeeId, fullName, department, position,
                        office, phone, email, login, hash, role.Id, isActive);
                }
                else
                {
                    EmployeeRepository.Insert(fullName, department, position, office, phone, email,
                        login, hash, role.Id, isActive);
                }

                // Если изменили себя — обновляем сессию.
                if (_isEdit && _original.EmployeeId == AppSession.EmployeeId)
                {
                    AppSession.SignIn(_original.EmployeeId, fullName, login, department, position,
                                      role.Id, role.Name);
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

