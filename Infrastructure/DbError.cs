using System;
using System.Data.SqlClient;

namespace ServiceDesk.Infrastructure
{
    /// <summary>Перевод технических ошибок MS SQL Server в понятные сообщения.</summary>
    public static class DbError
    {
        public static string Explain(Exception ex)
        {
            if (ex == null) return "Неизвестная ошибка.";

            var sqlEx = ex as SqlException;
            if (sqlEx != null)
                return ExplainSql(sqlEx);

            var inner = ex.InnerException as SqlException;
            if (inner != null)
                return ExplainSql(inner);

            if (ex is InvalidOperationException || ex is ArgumentException)
                return ex.Message;

            return ex.Message;
        }

        private static string ExplainSql(SqlException ex)
        {
            switch (ex.Number)
            {
                case 2627: // unique constraint
                case 2601: // unique index
                    return DescribeUnique(ex);
                case 547:  // FK / CHECK
                    return DescribeConstraint(ex);
                case 515:
                    return "Не заполнено обязательное поле. Проверьте введённые данные.";
                case 8152: // string truncation
                case 2628:
                    return "Слишком длинное значение в одном из полей — сократите текст.";
                case 245:
                    return "Некорректное числовое значение в поле.";
                case 547 + 1:
                    return ex.Message;
                case 4060:
                    return "Не удалось открыть базу данных «" + Db.DatabaseName + "» на сервере «" + Db.ServerName +
                           "». Проверьте права доступа и строку подключения.";
                case 18456:
                    return "Ошибка входа на сервер MS SQL Server. Проверьте учётные данные в App.config.";
                case 208:
                    return "В базе данных отсутствует требуемый объект (таблица или представление). " +
                           "Выполните скрипт развёртывания SQL\\ServiceDesk_Script.sql.";
                case 2812:
                    return "В базе данных отсутствует требуемая хранимая процедура. " +
                           "Выполните скрипт развёртывания SQL\\ServiceDesk_Script.sql.";
                case 53:
                case 2:
                case 40:
                    return "Сервер MS SQL Server недоступен по адресу «" + Db.ServerName + "». " +
                           "Проверьте, что служба SQL Server запущена и сеть доступна.";
                case 229:
                case 230:
                    return "Недостаточно прав для выполнения операции в базе данных.";
                case 3960:
                case 3961:
                    return "Запись была изменена другим пользователем. Обновите данные и повторите попытку.";
            }

            if (ex.Number == -2)
                return "Истекло время ожидания ответа от сервера БД. Повторите попытку позже.";

            return "Ошибка базы данных (" + ex.Number + "): " + ex.Message;
        }

        private static string DescribeUnique(SqlException ex)
        {
            string msg = ex.Message ?? string.Empty;
            if (msg.IndexOf("UQ_Employees_Login", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Такой логин уже существует. Укажите другой логин.";
            if (msg.IndexOf("UQ_Equipment_InventoryNumber", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Такой инвентарный номер уже зарегистрирован. Укажите другой номер.";
            if (msg.IndexOf("UQ_TicketCategories_Name", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Категория с таким названием уже существует.";
            if (msg.IndexOf("UQ_Roles_RoleName", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Роль с таким названием уже существует.";
            return "Нарушено ограничение уникальности: такое значение уже есть в базе данных.";
        }

        private static string DescribeConstraint(SqlException ex)
        {
            string msg = ex.Message ?? string.Empty;

            if (msg.IndexOf("CK_Equipment_Status", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Недопустимый статус оборудования. Разрешены: «В работе», «На складе», «В ремонте», «Списано».";
            if (msg.IndexOf("CK_Tickets_Status", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Недопустимый статус заявки. Разрешены: «Новая», «В работе», «Ожидает», «Решена», «Закрыта».";
            if (msg.IndexOf("CK_Tickets_Priority", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Недопустимый приоритет. Разрешены: «Низкий», «Средний», «Высокий», «Критический».";
            if (msg.IndexOf("CK_TicketCategories_SLA", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Норматив SLA должен быть положительным числом часов.";

            if (msg.IndexOf("FK_Tickets_Author", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Нельзя удалить сотрудника: он является автором заявок.";
            if (msg.IndexOf("FK_Tickets_Assignee", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Нельзя удалить сотрудника: он назначен исполнителем по заявкам.";
            if (msg.IndexOf("FK_AuditLog_Employees", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Нельзя удалить сотрудника: в журнале аудита есть записи о его действиях.";
            if (msg.IndexOf("FK_Employees_Roles", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Нельзя удалить роль: она назначена сотрудникам.";
            if (msg.IndexOf("FK_Tickets_Category", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Нельзя удалить категорию: по ней зарегистрированы заявки.";
            if (msg.IndexOf("FK_Tickets_Equipment", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Нельзя удалить оборудование: оно указано в заявках.";

            if (msg.IndexOf("DELETE", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Запись используется в других таблицах, удаление невозможно. " +
                       "Сначала измените или удалите связанные записи.";

            return "Операция нарушает ограничение целостности базы данных: " + FirstLine(msg);
        }

        private static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "неизвестная причина.";
            int i = s.IndexOf('\n');
            return i > 0 ? s.Substring(0, i).Trim() : s.Trim();
        }
    }
}
