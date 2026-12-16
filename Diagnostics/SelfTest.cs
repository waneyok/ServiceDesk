using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using ServiceDesk.Data;
using ServiceDesk.Infrastructure;

namespace ServiceDesk.Diagnostics
{
    /// <summary>
    /// Служебный функциональный тест слоя данных: ServiceDesk.exe --selftest &lt;файл-отчёта&gt;
    /// Проверяет CRUD, триггеры аудита, SESSION_CONTEXT и ограничения БД.
    /// </summary>
    internal static class SelfTest
    {
        private static readonly StringBuilder Log = new StringBuilder();
        private static int _passed;
        private static int _failed;

        public static bool TryRun(string[] args)
        {
            if (args == null || args.Length < 2) return false;
            if (!string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase)) return false;

            string reportPath = args[1];
            string createdTicket = null;

            try
            {
                Check("Db.Reload / строка подключения", () =>
                {
                    Db.Reload();
                    Assert(!string.IsNullOrWhiteSpace(Db.SqlConnectionString), "строка пуста");
                    Assert(Db.SqlConnectionString.IndexOf("metadata=", StringComparison.OrdinalIgnoreCase) < 0,
                        "в SqlConnectionString остались метаданные EF");
                    Info("Сервер: " + Db.ServerName + " / БД: " + Db.DatabaseName);
                });

                Check("Авторизация: верный пароль", () =>
                {
                    var r = EmployeeRepository.Authenticate("admin", "12345");
                    Assert(r.Success, "вход не выполнен: " + r.Message);
                    Assert(r.User.RoleId == 1, "роль не администратор");
                });

                Check("Авторизация: неверный пароль", () =>
                {
                    var r = EmployeeRepository.Authenticate("admin", "wrong-password");
                    Assert(!r.Success, "вход не должен был пройти");
                    Info("Сообщение: " + r.Message);
                });

                Check("Авторизация: несуществующий логин", () =>
                {
                    var r = EmployeeRepository.Authenticate("no-such-user", "12345678");
                    Assert(!r.Success, "вход не должен был пройти");
                });

                Check("SHA-256 хеш пароля 12345", () =>
                {
                    string h = Crypto.Sha256Hex("12345");
                    Assert(h.Length == 64, "длина хеша " + h.Length);
                    Assert(h == "5994471abb01112afcc18159f6cc74b4f511b99806da59b3caf5a9c173cacfc5",
                        "хеш не совпал: " + h);
                    Assert(Crypto.Verify("12345", h), "верификация не прошла");
                });

                Check("Дашборд: статистика", () =>
                {
                    var s = DashboardRepository.Load();
                    Assert(s.TotalTickets > 0, "нет заявок");
                    Info("Заявок: " + s.TotalTickets + ", просрочено: " + s.OverdueTickets +
                         ", техники: " + s.TotalEquipment + ", SLA: " + s.SlaCompliancePercent + "%");
                    Assert(s.ByStatus.Count > 0, "нет разбивки по статусам");
                    Assert(s.ByPriority.Count > 0, "нет разбивки по приоритетам");
                });

                Check("Заявки: чтение представления vw_TicketsFull", () =>
                {
                    var list = TicketRepository.LoadAll();
                    Assert(list.Count > 0, "список пуст");
                    var first = list[0];
                    Assert(!string.IsNullOrWhiteSpace(first.TicketNumber), "нет номера заявки");
                    Info("Загружено заявок: " + list.Count + ", первая: " + first.TicketNumber);
                });

                int categoryId = 0;
                Check("Категории: чтение + SLA", () =>
                {
                    var cats = CategoryRepository.LoadAll();
                    Assert(cats.Count > 0, "категорий нет");
                    categoryId = cats[0].CategoryId;
                    int sla = CategoryRepository.GetSlaHours(categoryId);
                    Assert(sla > 0, "SLA <= 0");
                    Info("Категория «" + cats[0].CategoryName + "», SLA " + sla + " ч.");
                });

                Check("Оборудование: чтение", () =>
                {
                    var eq = EquipmentRepository.LoadAll();
                    Assert(eq.Count > 0, "оборудования нет");
                    Info("Единиц техники: " + eq.Count);
                });

                Check("Сотрудники: чтение + роли", () =>
                {
                    var emps = EmployeeRepository.LoadAll();
                    Assert(emps.Count > 0, "сотрудников нет");
                    var roles = RoleRepository.LoadAll();
                    Assert(roles.Count == 3, "ожидалось 3 роли, получено " + roles.Count);
                    Info("Сотрудников: " + emps.Count + ", ролей: " + roles.Count);
                });

                // ---------------- INSERT заявки + триггер аудита ----------------

                int newTicketId = 0;
                Check("Заявка: INSERT + триггер TR_Tickets_AfterInsert", () =>
                {
                    int auditBefore = AuditRepository.Count();

                    var input = new TicketRepository.TicketInput
                    {
                        Title = "SELFTEST — автоматическая проверка CRUD",
                        Description = "Тестовая заявка, созданная автоматическим тестом слоя данных.",
                        Status = "Новая",
                        Priority = "Средний",
                        CreatedAt = DateTime.Now,
                        DeadlineAt = DateTime.Now.AddHours(8),
                        AuthorId = 1,
                        AssigneeId = null,
                        CategoryId = categoryId,
                        EquipmentId = null,
                        ResolutionComment = null
                    };

                    newTicketId = TicketRepository.Insert(input, 1);
                    Assert(newTicketId > 0, "не удалось создать заявку");

                    var created = TicketRepository.LoadById(newTicketId);
                    Assert(created != null, "заявка не читается после вставки");
                    Assert(created.TicketNumber == "SD-" + newTicketId.ToString("00000"),
                        "вычисляемый номер неверен: " + created.TicketNumber);
                    createdTicket = created.TicketNumber;

                    int auditAfter = AuditRepository.Count();
                    Assert(auditAfter == auditBefore + 1,
                        "триггер не записал аудит (было " + auditBefore + ", стало " + auditAfter + ")");

                    var log = AuditRepository.LoadForTicket(newTicketId);
                    Assert(log.Count >= 1, "нет записей аудита по заявке");
                    Assert(log[0].ActionType == "Создание заявки", "тип действия: " + log[0].ActionType);
                    Assert(log[0].ChangedByEmployeeId == 1,
                        "автор изменения не совпал (SESSION_CONTEXT): " + log[0].ChangedByEmployeeId);

                    Info("Создана " + created.TicketNumber + ", аудит: " + log[0].ActionType +
                         " / " + log[0].EmployeeDisplay);
                });

                Check("Заявка: UPDATE статуса + приоритета + триггер AfterUpdate", () =>
                {
                    var row = TicketRepository.LoadById(newTicketId);
                    Assert(row != null, "заявка не найдена");

                    int auditBefore = AuditRepository.Count();

                    var input = new TicketRepository.TicketInput
                    {
                        Title = row.Title + " (обновлено)",
                        Description = row.Description,
                        Status = "В работе",
                        Priority = "Высокий",
                        CreatedAt = row.CreatedAt,
                        DeadlineAt = row.DeadlineAt,
                        AuthorId = row.AuthorId,
                        AssigneeId = 2,
                        CategoryId = row.CategoryId,
                        EquipmentId = null,
                        ResolutionComment = "Принято в работу тестовым сценарием."
                    };

                    TicketRepository.Update(newTicketId, input, 1);

                    var updated = TicketRepository.LoadById(newTicketId);
                    Assert(updated.Status == "В работе", "статус не обновился");
                    Assert(updated.Priority == "Высокий", "приоритет не обновился");
                    Assert(updated.AssigneeId == 2, "исполнитель не обновился");

                    int auditAfter = AuditRepository.Count();
                    Assert(auditAfter > auditBefore,
                        "триггер не записал изменения (было " + auditBefore + ", стало " + auditAfter + ")");

                    var log = AuditRepository.LoadForTicket(newTicketId);
                    var actions = string.Join(", ", log.Select(l => l.ActionType).Distinct());
                    Assert(log.Any(l => l.ActionType == "Смена статуса"), "нет записи о смене статуса");
                    Assert(log.Any(l => l.ActionType == "Назначение исполнителя"), "нет записи о назначении");
                    Assert(log.Any(l => l.ActionType == "Изменение приоритета"), "нет записи о приоритете");
                    Info("Записи аудита: " + actions);
                });

                Check("Заявка: sp_UpdateTicketStatus", () =>
                {
                    TicketRepository.UpdateStatus(newTicketId, "Ожидает", 2,
                        "Проверка хранимой процедуры.", 1);

                    var row = TicketRepository.LoadById(newTicketId);
                    Assert(row.Status == "Ожидает", "статус не изменился: " + row.Status);
                    Info("Статус через процедуру: " + row.Status);
                });

                Check("Заявка: UPDATE через sp + триггер закрытия", () =>
                {
                    TicketRepository.UpdateStatus(newTicketId, "Решена", 2,
                        "Закрыто тестовым сценарием.", 1);

                    var row = TicketRepository.LoadById(newTicketId);
                    Assert(row.Status == "Решена", "статус не изменился");
                    Assert(row.ClosedAt.HasValue, "ClosedAt не заполнен триггером");
                    Info("ClosedAt = " + row.ClosedAt.Value.ToString("dd.MM.yyyy HH:mm:ss"));
                });

                Check("Оборудование: INSERT / UPDATE / DELETE", () =>
                {
                    string inv = "TEST-" + DateTime.Now.ToString("HHmmss");

                    int id = EquipmentRepository.Insert(inv, "Рабочая станция", "SelfTest Model",
                        "SN-TEST", "На складе", null, "Тестовая зона", DateTime.Today, DateTime.Today.AddYears(1),
                        "Создано автотестом");

                    var created = EquipmentRepository.LoadById(id);
                    Assert(created != null && created.InventoryNumber == inv, "оборудование не создано");

                    EquipmentRepository.Update(id, inv, "Рабочая станция", "SelfTest Model v2",
                        "SN-TEST", "В работе", 2, "Каб. 105", DateTime.Today,
                        DateTime.Today.AddYears(2), "Обновлено автотестом");

                    var updated = EquipmentRepository.LoadById(id);
                    Assert(updated.ModelName == "SelfTest Model v2", "модель не обновилась");
                    Assert(updated.Status == "В работе", "статус не обновился");
                    Assert(updated.AssignedToEmployeeId == 2, "сотрудник не привязан");

                    EquipmentRepository.Delete(id);
                    Assert(EquipmentRepository.LoadById(id) == null, "оборудование не удалено");
                    Info("Цикл INSERT → UPDATE → DELETE выполнен для " + inv);
                });

                Check("Оборудование: CHECK-ограничение статуса", () =>
                {
                    bool rejected = false;
                    try
                    {
                        EquipmentRepository.Insert("TEST-BAD-" + DateTime.Now.ToString("HHmmss"),
                            "Тест", "Bad Status", null, "Неверный статус", null, null, null, null, null);
                    }
                    catch (Exception ex)
                    {
                        rejected = true;
                        Info("Ожидаемо отклонено: " + DbError.Explain(ex));
                    }
                    Assert(rejected, "CHECK-ограничение не сработало");
                });

                Check("Сотрудники: INSERT / UPDATE / DELETE + SHA-256", () =>
                {
                    string login = "selftest_" + DateTime.Now.ToString("HHmmss");
                    string hash = Crypto.Sha256Hex("testpass123");

                    int id = EmployeeRepository.Insert("Тестов Тест Тестович", "Тестовый отдел",
                        "Инженер", "Каб. 999", "9999", "test@rtk-local.ru", login, hash, 3, true);

                    var created = EmployeeRepository.LoadById(id);
                    Assert(created != null, "сотрудник не создан");
                    Assert(created.PasswordHash == hash, "хеш не сохранён");

                    var auth = EmployeeRepository.Authenticate(login, "testpass123");
                    Assert(auth.Success, "авторизация нового сотрудника не прошла");

                    string newHash = Crypto.Sha256Hex("newpass456");
                    EmployeeRepository.Update(id, "Тестов Тест Тестович", "Тестовый отдел",
                        "Ведущий инженер", "Каб. 999", "9999", "test@rtk-local.ru", login, newHash, 2, false);

                    var updated = EmployeeRepository.LoadById(id);
                    Assert(updated.RoleId == 2, "роль не обновилась");
                    Assert(!updated.IsActive, "флаг активности не снят");

                    var auth2 = EmployeeRepository.Authenticate(login, "newpass456");
                    Assert(!auth2.Success, "заблокированный пользователь не должен входить");
                    Info("Сообщение: " + auth2.Message);

                    EmployeeRepository.Delete(id);
                    Assert(EmployeeRepository.LoadById(id) == null, "сотрудник не удалён");
                });

                Check("Сотрудники: уникальность логина", () =>
                {
                    bool rejected = false;
                    try
                    {
                        EmployeeRepository.Insert("Дубль Логина", "Отдел", "Должность", null, null, null,
                            "admin", Crypto.Sha256Hex("x"), 3, true);
                    }
                    catch (Exception ex)
                    {
                        rejected = true;
                        Info("Ожидаемо отклонено: " + DbError.Explain(ex));
                    }
                    Assert(rejected, "уникальность логина не проверена БД");
                });

                Check("Категории: INSERT / UPDATE / DELETE", () =>
                {
                    string name = "SELFTEST " + DateTime.Now.ToString("HHmmss");
                    int id = CategoryRepository.Insert(name, 12);

                    int sla = CategoryRepository.GetSlaHours(id);
                    Assert(sla == 12, "SLA не сохранился: " + sla);

                    CategoryRepository.Update(id, name + " (upd)", 6);
                    Assert(CategoryRepository.GetSlaHours(id) == 6, "SLA не обновился");

                    CategoryRepository.Delete(id);
                    Info("Цикл CRUD категории выполнен");
                });

                Check("Категории: CHECK SLA > 0", () =>
                {
                    bool rejected = false;
                    try
                    {
                        CategoryRepository.Insert("SELFTEST-BAD-" + DateTime.Now.ToString("HHmmss"), 0);
                    }
                    catch (Exception ex)
                    {
                        rejected = true;
                        Info("Ожидаемо отклонено: " + DbError.Explain(ex));
                    }
                    Assert(rejected, "CHECK SLA > 0 не сработал");
                });

                Check("Роли: INSERT / UPDATE / DELETE", () =>
                {
                    string name = "SELFTEST_ROLE_" + DateTime.Now.ToString("HHmmss");
                    int id = RoleRepository.Insert(name, "Тестовая роль");

                    var roles = RoleRepository.LoadAll();
                    Assert(roles.Any(r => r.RoleId == id), "роль не создана");

                    RoleRepository.Update(id, name + "_UPD", "Обновлено");
                    roles = RoleRepository.LoadAll();
                    Assert(roles.Any(r => r.RoleId == id && r.RoleName == name + "_UPD"), "роль не обновилась");

                    RoleRepository.Delete(id);
                    Info("Цикл CRUD роли выполнен");
                });

                Check("Журнал аудита: фильтрация по типу действия", () =>
                {
                    var types = AuditRepository.LoadActionTypes();
                    Assert(types.Count > 0, "типов действий нет");
                    var all = AuditRepository.LoadAll();
                    Assert(all.Count > 0, "журнал пуст");
                    Info("Типов действий: " + string.Join(", ", types));
                    Info("Всего записей: " + all.Count);
                });

                Check("Удаление заявки: каскадный аудит", () =>
                {
                    Assert(newTicketId > 0, "нет заявки для удаления");

                    int auditBefore = AuditRepository.Count();
                    int ticketAudit = AuditRepository.LoadForTicket(newTicketId).Count;

                    TicketRepository.Delete(newTicketId);

                    Assert(TicketRepository.LoadById(newTicketId) == null, "заявка не удалена");
                    Assert(AuditRepository.Count() == auditBefore - ticketAudit,
                        "каскадное удаление аудита не сработало");

                    Info("Удалено записей аудита вместе с заявкой: " + ticketAudit);
                    createdTicket = null;
                });

                Check("Права ролей: матрица доступа", () =>
                {
                    AppSession.SignIn(1, "Админ", "admin", "ИТ", "Сисадмин", 1, "Системный администратор");
                    Assert(AppSession.CanManageEmployees && AppSession.CanDeleteTickets &&
                           AppSession.CanViewAudit && AppSession.CanManageEquipment, "права админа неверны");

                    AppSession.SignIn(3, "Рук", "kovalev", "ИТ", "Начальник", 2, "Руководитель отдела");
                    Assert(!AppSession.CanManageEmployees && !AppSession.CanDeleteTickets &&
                           AppSession.CanEditTickets && AppSession.CanViewAudit &&
                           !AppSession.CanManageEquipment, "права руководителя неверны");

                    AppSession.SignIn(4, "Сотр", "smirnova", "ОК", "Специалист", 3, "Сотрудник офиса");
                    Assert(AppSession.CanCreateTickets && !AppSession.CanEditTickets &&
                           !AppSession.CanViewAllTickets && !AppSession.CanViewEmployees &&
                           !AppSession.CanViewAudit && !AppSession.CanManageEquipment,
                           "права сотрудника неверны");
                    Assert(AppSession.CanSeeTicket(4, null), "сотрудник не видит свою заявку");
                    Assert(!AppSession.CanSeeTicket(5, null), "сотрудник видит чужую заявку");
                });

                // ---------------- Кнопка «Обновить» без перезапуска ----------------

                Check("F5: перечитывание App.config и переподключение", () =>
                {
                    // Меняем строку подключения в файле на диске «на лету».
                    string cfgPath = Db.ConfigPath;
                    Assert(File.Exists(cfgPath), "не найден файл конфигурации: " + cfgPath);

                    string original = File.ReadAllText(cfgPath);
                    string bogus = original.Replace("initial catalog=ServiceDeskRostelecom;",
                                                    "initial catalog=ServiceDeskRostelecom_MISSING;");
                    Assert(bogus != original, "не удалось подменить строку подключения в конфиге");

                    try
                    {
                        File.WriteAllText(cfgPath, bogus);
                        Db.Reload();

                        string err;
                        bool ok = Db.TryTestConnection(out err);
                        Assert(!ok, "подключение к несуществующей БД не должно проходить");
                        Assert(Db.DatabaseName == "ServiceDeskRostelecom_MISSING",
                            "имя БД не обновилось из конфига: " + Db.DatabaseName);
                        Info("Новая БД из конфига: " + Db.DatabaseName + " → недоступна (ожидаемо)");
                    }
                    finally
                    {
                        // Возвращаем рабочий конфиг и убеждаемся, что подключение восстановилось.
                        File.WriteAllText(cfgPath, original);
                        Db.Reload();
                    }

                    string err2;
                    bool ok2 = Db.TryTestConnection(out err2);
                    Assert(ok2, "после возврата конфига подключение не восстановилось: " + err2);
                    Assert(Db.DatabaseName == "ServiceDeskRostelecom", "имя БД не вернулось: " + Db.DatabaseName);

                    var tickets = TicketRepository.LoadAll();
                    Assert(tickets.Count > 0, "данные не читаются после переподключения");
                    Info("Переподключение без перезапуска: " + Db.EndpointDisplay +
                         " (" + tickets.Count + " заявок)");
                });

                Check("F5: индикатор сервера/БД в строке состояния", () =>
                {
                    string endpoint = Db.EndpointDisplay;
                    Assert(endpoint.Contains("SQLEXPRESS"), "сервер не в индикаторе: " + endpoint);
                    Assert(endpoint.Contains("ServiceDeskRostelecom"), "БД не в индикаторе: " + endpoint);
                    Info("Строка состояния: " + endpoint + " · " + Db.AuthMode);
                });

                Check("F5: пересоздание ADO-контекста (DbContext)", () =>
                {
                    using (var ctx = Db.CreateContext())
                    {
                        Assert(ctx != null, "контекст не создан");

                        int tickets = ctx.Tickets.Count();
                        int employees = ctx.Employees.Count();
                        int equipment = ctx.Equipment.Count();

                        Assert(tickets > 0, "контекст не видит заявок");
                        Assert(employees > 0, "контекст не видит сотрудников");
                        Assert(equipment > 0, "контекст не видит оборудования");

                        Info("DbContext через DbSet: заявок " + tickets +
                             ", сотрудников " + employees + ", техники " + equipment);
                    }

                    // Пересоздаём контекст ещё раз — как при повторном нажатии F5.
                    Db.Reload();
                    using (var ctx2 = Db.CreateContext())
                    {
                        Assert(ctx2.Tickets.Count() > 0, "пересозданный контекст не работает");
                    }
                    Info("Повторное пересоздание контекста успешно");
                });
            }
            catch (Exception ex)
            {
                _failed++;
                Log.AppendLine("FATAL: " + ex);
            }
            finally
            {
                // Уборка, если тест прервался.
                if (createdTicket != null)
                {
                    try
                    {
                        var list = TicketRepository.LoadAll()
                            .Where(t => t.Title.StartsWith("SELFTEST", StringComparison.Ordinal))
                            .ToList();
                        foreach (var t in list) TicketRepository.Delete(t.TicketId);
                    }
                    catch { }
                }
            }

            Log.AppendLine();
            Log.AppendLine("==================================================");
            Log.AppendLine("ИТОГО: успешно " + _passed + ", провалено " + _failed);
            Log.AppendLine("==================================================");

            try
            {
                File.WriteAllText(reportPath, Log.ToString(), Encoding.UTF8);
            }
            catch { }

            Application.Current.Shutdown(_failed == 0 ? 0 : 1);
            return true;
        }

        private static void Check(string name, Action action)
        {
            try
            {
                action();
                _passed++;
                Log.AppendLine("[ OK ] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Log.AppendLine("[FAIL] " + name);
                Log.AppendLine("       " + ex.Message.Replace("\r\n", " ").Replace("\n", " "));
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void Info(string message)
        {
            Log.AppendLine("       · " + message);
        }
    }
}


