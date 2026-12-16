using System;

namespace ServiceDesk.Infrastructure
{
    /// <summary>Роли системы (совпадают с данными таблицы dbo.Roles).</summary>
    public enum UserRole
    {
        Unknown = 0,
        SystemAdministrator = 1,
        DepartmentHead = 2,
        OfficeEmployee = 3
    }

    /// <summary>Текущий авторизованный пользователь и его права.</summary>
    public static class AppSession
    {
        public static int EmployeeId { get; set; }
        public static string FullName { get; set; }
        public static string Login { get; set; }
        public static string Department { get; set; }
        public static string Position { get; set; }
        public static string RoleName { get; set; }
        public static int RoleId { get; set; }
        public static UserRole Role { get; set; }

        public static bool IsAuthenticated { get { return EmployeeId > 0; } }

        public static void SignIn(int employeeId, string fullName, string login, string department,
                                  string position, int roleId, string roleName)
        {
            EmployeeId = employeeId;
            FullName = fullName;
            Login = login;
            Department = department;
            Position = position;
            RoleId = roleId;
            RoleName = roleName;
            Role = ParseRole(roleId, roleName);
        }

        public static void SignOut()
        {
            EmployeeId = 0;
            FullName = null;
            Login = null;
            Department = null;
            Position = null;
            RoleName = null;
            RoleId = 0;
            Role = UserRole.Unknown;
        }

        public static UserRole ParseRole(int roleId, string roleName)
        {
            switch (roleId)
            {
                case 1: return UserRole.SystemAdministrator;
                case 2: return UserRole.DepartmentHead;
                case 3: return UserRole.OfficeEmployee;
            }

            string n = (roleName ?? string.Empty).ToLowerInvariant();
            if (n.Contains("администратор")) return UserRole.SystemAdministrator;
            if (n.Contains("руководител")) return UserRole.DepartmentHead;
            if (n.Contains("сотрудник")) return UserRole.OfficeEmployee;
            return UserRole.Unknown;
        }

        public static bool IsAdmin { get { return Role == UserRole.SystemAdministrator; } }
        public static bool IsManager { get { return Role == UserRole.DepartmentHead; } }
        public static bool IsOfficeEmployee { get { return Role == UserRole.OfficeEmployee; } }

        /// <summary>Инициалы для аватара: «Соколов Артём Сергеевич» → «СА».</summary>
        public static string Initials
        {
            get
            {
                if (string.IsNullOrWhiteSpace(FullName)) return "?";
                var parts = FullName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return "?";
                if (parts.Length == 1) return parts[0].Substring(0, 1).ToUpperInvariant();
                return (parts[0].Substring(0, 1) + parts[1].Substring(0, 1)).ToUpperInvariant();
            }
        }

        /// <summary>Короткая подпись ФИО: «Соколов А. С.»</summary>
        public static string ShortName
        {
            get
            {
                if (string.IsNullOrWhiteSpace(FullName)) return "—";
                var p = FullName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 3) return p[0] + " " + p[1].Substring(0, 1) + ". " + p[2].Substring(0, 1) + ".";
                return FullName;
            }
        }

        // ------------------------- Матрица прав -------------------------

        /// <summary>Создание/редактирование заявок, назначение исполнителей, статусы.</summary>
        public static bool CanEditTickets { get { return IsAdmin || IsManager; } }

        /// <summary>Создание заявки доступно всем авторизованным ролям.</summary>
        public static bool CanCreateTickets { get { return IsAdmin || IsManager || IsOfficeEmployee; } }

        public static bool CanDeleteTickets { get { return IsAdmin; } }

        /// <summary>Видит все заявки (админ и руководитель).</summary>
        public static bool CanViewAllTickets { get { return IsAdmin || IsManager; } }

        public static bool CanManageEquipment { get { return IsAdmin; } }
        public static bool CanViewEquipment { get { return true; } }

        public static bool CanViewEmployees { get { return IsAdmin || IsManager; } }
        public static bool CanManageEmployees { get { return IsAdmin; } }

        public static bool CanViewCategories { get { return IsAdmin || IsManager; } }
        public static bool CanManageCategories { get { return IsAdmin; } }

        public static bool CanViewRoles { get { return IsAdmin || IsManager; } }
        public static bool CanManageRoles { get { return IsAdmin; } }

        public static bool CanViewAudit { get { return IsAdmin || IsManager; } }

        /// <summary>Заявка видна текущему пользователю?</summary>
        public static bool CanSeeTicket(int authorId, int? assigneeId)
        {
            if (CanViewAllTickets) return true;
            return authorId == EmployeeId || (assigneeId.HasValue && assigneeId.Value == EmployeeId);
        }
    }
}
