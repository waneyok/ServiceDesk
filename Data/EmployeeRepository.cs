using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Data
{
    /// <summary>Сотрудники (пользователи системы) и аутентификация.</summary>
    public static class EmployeeRepository
    {
        private const string SelectBase = @"
SELECT  e.EmployeeId, e.FullName, e.Department, e.Position, e.OfficeRoom,
        e.PhoneInternal, e.Email, e.Login, e.PasswordHash, e.RoleId,
        r.RoleName, e.IsActive, e.CreatedAt
FROM    dbo.Employees e
INNER JOIN dbo.Roles r ON e.RoleId = r.RoleId";

        public static List<EmployeeRow> LoadAll()
        {
            return Sql.Query(SelectBase + " ORDER BY e.FullName", Map);
        }

        public static EmployeeRow LoadById(int id)
        {
            var list = Sql.Query(SelectBase + " WHERE e.EmployeeId = @id", Map, Sql.P("@id", id));
            return list.Count > 0 ? list[0] : null;
        }

        private static EmployeeRow Map(SqlDataReader r)
        {
            return new EmployeeRow
            {
                EmployeeId = Sql.GetInt(r, "EmployeeId"),
                FullName = Sql.GetString(r, "FullName"),
                Department = Sql.GetString(r, "Department"),
                Position = Sql.GetString(r, "Position"),
                OfficeRoom = Sql.GetString(r, "OfficeRoom"),
                PhoneInternal = Sql.GetString(r, "PhoneInternal"),
                Email = Sql.GetString(r, "Email"),
                Login = Sql.GetString(r, "Login"),
                PasswordHash = Sql.GetString(r, "PasswordHash"),
                RoleId = Sql.GetInt(r, "RoleId"),
                RoleName = Sql.GetString(r, "RoleName"),
                IsActive = Sql.GetBool(r, "IsActive"),
                CreatedAt = Sql.GetDateTime(r, "CreatedAt")
            };
        }

        // ----------------------------- Авторизация -----------------------------

        public sealed class AuthResult
        {
            public bool Success { get; set; }
            public string Message { get; set; }
            public EmployeeRow User { get; set; }
        }

        /// <summary>
        /// Проверка пользователя по Login + IsActive = 1 и сверка SHA-256 хеша пароля.
        /// </summary>
        public static AuthResult Authenticate(string login, string password)
        {
            if (string.IsNullOrWhiteSpace(login))
                return new AuthResult { Success = false, Message = "Введите логин." };
            if (string.IsNullOrEmpty(password))
                return new AuthResult { Success = false, Message = "Введите пароль." };

            var user = Sql.Query(SelectBase + " WHERE e.Login = @login",
                                 Map, Sql.P("@login", login.Trim()));

            if (user.Count == 0)
                return new AuthResult { Success = false, Message = "Пользователь с таким логином не найден." };

            var u = user[0];

            if (!u.IsActive)
                return new AuthResult
                {
                    Success = false,
                    Message = "Учётная запись заблокирована. Обратитесь к системному администратору."
                };

            if (!Crypto.Verify(password, u.PasswordHash))
                return new AuthResult { Success = false, Message = "Неверный пароль. Проверьте раскладку клавиатуры." };

            return new AuthResult { Success = true, User = u };
        }

        /// <summary>Проверка доступности БД для экрана входа.</summary>
        public static bool TryPingDatabase(out string error)
        {
            return Db.TryTestConnection(out error);
        }

        // ------------------------------- CRUD -------------------------------

        public static int Insert(string fullName, string department, string position, string officeRoom,
                                 string phone, string email, string login, string passwordHash,
                                 int roleId, bool isActive)
        {
            const string sql = @"
INSERT INTO dbo.Employees
    (FullName, Department, Position, OfficeRoom, PhoneInternal, Email, Login, PasswordHash, RoleId, IsActive)
VALUES
    (@FullName, @Department, @Position, @OfficeRoom, @Phone, @Email, @Login, @PasswordHash, @RoleId, @IsActive);
SELECT CAST(SCOPE_IDENTITY() AS INT);";

            return Sql.Scalar<int>(sql,
                Sql.P("@FullName", fullName),
                Sql.P("@Department", department),
                Sql.P("@Position", position),
                Sql.P("@OfficeRoom", officeRoom),
                Sql.P("@Phone", phone),
                Sql.P("@Email", email),
                Sql.P("@Login", login),
                Sql.P("@PasswordHash", passwordHash),
                Sql.P("@RoleId", roleId),
                Sql.P("@IsActive", isActive));
        }

        public static void Update(int employeeId, string fullName, string department, string position,
                                  string officeRoom, string phone, string email, string login,
                                  string passwordHash, int roleId, bool isActive)
        {
            const string sql = @"
UPDATE dbo.Employees
SET FullName      = @FullName,
    Department    = @Department,
    Position      = @Position,
    OfficeRoom    = @OfficeRoom,
    PhoneInternal = @Phone,
    Email         = @Email,
    Login         = @Login,
    PasswordHash  = @PasswordHash,
    RoleId        = @RoleId,
    IsActive      = @IsActive
WHERE EmployeeId = @Id;";

            Sql.Execute(sql,
                Sql.P("@FullName", fullName),
                Sql.P("@Department", department),
                Sql.P("@Position", position),
                Sql.P("@OfficeRoom", officeRoom),
                Sql.P("@Phone", phone),
                Sql.P("@Email", email),
                Sql.P("@Login", login),
                Sql.P("@PasswordHash", passwordHash),
                Sql.P("@RoleId", roleId),
                Sql.P("@IsActive", isActive),
                Sql.P("@Id", employeeId));
        }

        public static void Delete(int employeeId)
        {
            Sql.Execute("DELETE FROM dbo.Employees WHERE EmployeeId = @id", Sql.P("@id", employeeId));
        }

        public static bool LoginExists(string login, int excludeEmployeeId)
        {
            int n = Sql.Scalar<int>(
                "SELECT COUNT(*) FROM dbo.Employees WHERE Login = @login AND EmployeeId <> @id",
                Sql.P("@login", login), Sql.P("@id", excludeEmployeeId));
            return n > 0;
        }

        public static int CountRelatedTickets(int employeeId)
        {
            return Sql.Scalar<int>(
                "SELECT (SELECT COUNT(*) FROM dbo.Tickets WHERE AuthorId = @id) + (SELECT COUNT(*) FROM dbo.Tickets WHERE AssigneeId = @id)",
                Sql.P("@id", employeeId));
        }

        /// <summary>Список исполнителей (ИТ-специалисты: админы и руководители).</summary>
        public static List<LookupItem> LoadAssignableEmployees()
        {
            return Sql.Query(
                @"SELECT EmployeeId, FullName FROM dbo.Employees
                  WHERE IsActive = 1
                  ORDER BY FullName",
                r => new LookupItem(Sql.GetInt(r, "EmployeeId"), Sql.GetString(r, "FullName")));
        }
    }
}
