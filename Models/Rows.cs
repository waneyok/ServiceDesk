using System;

namespace ServiceDesk.Models
{
    /// <summary>Плоская строка журнала аудита с расшифровкой связанных сущностей.</summary>
    public class AuditRow
    {
        public long LogId { get; set; }
        public int TicketId { get; set; }
        public string TicketNumber { get; set; }
        public string TicketTitle { get; set; }
        public int? ChangedByEmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string ActionType { get; set; }
        public string OldValue { get; set; }
        public string NewValue { get; set; }
        public DateTime ChangedAt { get; set; }
        public string Details { get; set; }

        public string ChangedAtDisplay { get { return ChangedAt.ToString("dd.MM.yyyy HH:mm:ss"); } }

        public string EmployeeDisplay
        {
            get { return string.IsNullOrWhiteSpace(EmployeeName) ? "Система" : EmployeeName; }
        }

        public string OldValueDisplay
        {
            get { return string.IsNullOrWhiteSpace(OldValue) ? "—" : OldValue; }
        }

        public string NewValueDisplay
        {
            get { return string.IsNullOrWhiteSpace(NewValue) ? "—" : NewValue; }
        }

        public string TicketDisplay
        {
            get
            {
                if (string.IsNullOrWhiteSpace(TicketNumber)) return "SD-" + TicketId.ToString("00000");
                return TicketNumber;
            }
        }
    }

    /// <summary>Плоская строка оборудования с ФИО закреплённого сотрудника.</summary>
    public class EquipmentRow
    {
        public int EquipmentId { get; set; }
        public string InventoryNumber { get; set; }
        public string EquipmentType { get; set; }
        public string ModelName { get; set; }
        public string SerialNumber { get; set; }
        public string Status { get; set; }
        public int? AssignedToEmployeeId { get; set; }
        public string AssignedToEmployeeName { get; set; }
        public string Location { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public DateTime? WarrantyUntil { get; set; }
        public string Notes { get; set; }

        public string AssignedDisplay
        {
            get { return string.IsNullOrWhiteSpace(AssignedToEmployeeName) ? "Не закреплено" : AssignedToEmployeeName; }
        }

        public string PurchaseDisplay
        {
            get { return PurchaseDate.HasValue ? PurchaseDate.Value.ToString("dd.MM.yyyy") : "—"; }
        }

        public string WarrantyDisplay
        {
            get { return WarrantyUntil.HasValue ? WarrantyUntil.Value.ToString("dd.MM.yyyy") : "—"; }
        }

        public bool IsWarrantyExpired
        {
            get { return WarrantyUntil.HasValue && WarrantyUntil.Value.Date < DateTime.Today; }
        }

        public string ModelFullDisplay
        {
            get
            {
                if (string.IsNullOrWhiteSpace(EquipmentType)) return ModelName;
                return EquipmentType + " · " + ModelName;
            }
        }
    }

    /// <summary>Плоская строка сотрудника с названием роли.</summary>
    public class EmployeeRow
    {
        public int EmployeeId { get; set; }
        public string FullName { get; set; }
        public string Department { get; set; }
        public string Position { get; set; }
        public string OfficeRoom { get; set; }
        public string PhoneInternal { get; set; }
        public string Email { get; set; }
        public string Login { get; set; }
        public string PasswordHash { get; set; }
        public int RoleId { get; set; }
        public string RoleName { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }

        public string IsActiveDisplay { get { return IsActive ? "Активен" : "Заблокирован"; } }

        /// <summary>Инициалы для аватара: «Соколов Артём Сергеевич» → «СА».</summary>
        public string Initials
        {
            get
            {
                if (string.IsNullOrWhiteSpace(FullName)) return "?";
                var p = FullName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) return "?";
                if (p.Length == 1) return p[0].Substring(0, 1).ToUpperInvariant();
                return (p[0].Substring(0, 1) + p[1].Substring(0, 1)).ToUpperInvariant();
            }
        }

        public string CreatedDisplay { get { return CreatedAt.ToString("dd.MM.yyyy"); } }

        public string ContactsDisplay
        {
            get
            {
                string phone = string.IsNullOrWhiteSpace(PhoneInternal) ? "—" : "вн. " + PhoneInternal;
                string email = string.IsNullOrWhiteSpace(Email) ? "—" : Email;
                return phone + "  ·  " + email;
            }
        }

        public string OfficeDisplay
        {
            get { return string.IsNullOrWhiteSpace(OfficeRoom) ? "—" : OfficeRoom; }
        }
    }

    /// <summary>Плоская строка категории заявки.</summary>
    public class CategoryRow
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; }
        public int DefaultSlaHours { get; set; }
        public int TicketsCount { get; set; }

        public string SlaDisplay
        {
            get
            {
                if (DefaultSlaHours < 24) return DefaultSlaHours + " ч.";
                if (DefaultSlaHours % 24 == 0) return (DefaultSlaHours / 24) + " дн. (" + DefaultSlaHours + " ч.)";
                return DefaultSlaHours + " ч.";
            }
        }

        public string NameWithSla
        {
            get { return CategoryName + "  ·  SLA " + DefaultSlaHours + " ч."; }
        }

        /// <summary>Доля категории среди всех заявок (заполняется представлением).</summary>
        public double SharePercent { get; set; }

        public string PercentText { get { return Math.Round(SharePercent) + "%"; } }

        public System.Windows.GridLength StarWidth
        {
            get
            {
                double p = Math.Max(0, Math.Min(100, SharePercent));
                if (p <= 0) return new System.Windows.GridLength(0, System.Windows.GridUnitType.Star);
                return new System.Windows.GridLength(p, System.Windows.GridUnitType.Star);
            }
        }

        public System.Windows.GridLength RemainderStar
        {
            get
            {
                double p = Math.Max(0, Math.Min(100, SharePercent));
                return new System.Windows.GridLength(Math.Max(0.01, 100 - p), System.Windows.GridUnitType.Star);
            }
        }
    }

    /// <summary>Плоская строка роли.</summary>
    public class RoleRow
    {
        public int RoleId { get; set; }
        public string RoleName { get; set; }
        public string Description { get; set; }
        public int EmployeesCount { get; set; }

        public string DescriptionDisplay
        {
            get { return string.IsNullOrWhiteSpace(Description) ? "—" : Description; }
        }
    }

    /// <summary>Лёгкая пара «значение — подпись» для выпадающих списков.</summary>
    public class LookupItem
    {
        public int Id { get; set; }
        public string Name { get; set; }

        public LookupItem() { }

        public LookupItem(int id, string name)
        {
            Id = id;
            Name = name;
        }

        public override string ToString()
        {
            return Name;
        }
    }
}
