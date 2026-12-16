using System;

namespace ServiceDesk.Models
{
    /// <summary>Строка представления dbo.vw_TicketsFull.</summary>
    public class TicketRow
    {
        public int TicketId { get; set; }
        public string TicketNumber { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Status { get; set; }
        public string Priority { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime DeadlineAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public bool IsOverdue { get; set; }

        public int AuthorId { get; set; }
        public string AuthorName { get; set; }
        public string AuthorDepartment { get; set; }
        public string AuthorRoom { get; set; }

        public int? AssigneeId { get; set; }
        public string AssigneeName { get; set; }

        public int CategoryId { get; set; }
        public string CategoryName { get; set; }

        public int? EquipmentId { get; set; }
        public string EquipmentInventoryNumber { get; set; }
        public string EquipmentModelName { get; set; }

        public string ResolutionComment { get; set; }

        // ------------------- вычисляемые свойства для UI -------------------

        public bool IsClosed
        {
            get { return Status == "Решена" || Status == "Закрыта"; }
        }

        public string EquipmentDisplay
        {
            get
            {
                if (!EquipmentId.HasValue) return "—";
                string inv = EquipmentInventoryNumber ?? "—";
                return string.IsNullOrWhiteSpace(EquipmentModelName) ? inv : inv + " · " + EquipmentModelName;
            }
        }

        public string CreatedDisplay { get { return CreatedAt.ToString("dd.MM.yyyy HH:mm"); } }

        public string DeadlineDisplay { get { return DeadlineAt.ToString("dd.MM.yyyy HH:mm"); } }

        public string AuthorShort { get { return Shorten(AuthorName); } }

        /// <summary>Остаток времени до дедлайна в человекочитаемом виде.</summary>
        public string SlaLeftDisplay
        {
            get
            {
                if (IsClosed) return "Исполнена";
                var left = DeadlineAt - DateTime.Now;
                if (left.TotalMinutes < 0)
                {
                    var over = DateTime.Now - DeadlineAt;
                    if (over.TotalDays >= 1) return "Просрочено на " + (int)over.TotalDays + " дн.";
                    if (over.TotalHours >= 1) return "Просрочено на " + (int)over.TotalHours + " ч.";
                    return "Просрочено на " + Math.Max(1, (int)over.TotalMinutes) + " мин.";
                }
                if (left.TotalDays >= 1) return "Осталось " + (int)left.TotalDays + " дн.";
                if (left.TotalHours >= 1) return "Осталось " + (int)left.TotalHours + " ч.";
                return "Осталось " + Math.Max(1, (int)left.TotalMinutes) + " мин.";
            }
        }

        public int SlaPercentLeft
        {
            get
            {
                double total = (DeadlineAt - CreatedAt).TotalMinutes;
                if (total <= 0) return 0;
                double left = (DeadlineAt - DateTime.Now).TotalMinutes;
                if (left <= 0) return 0;
                return (int)Math.Min(100, Math.Round(left / total * 100));
            }
        }

        /// <summary>Доля оставшегося времени SLA для мини-индикатора в таблице.</summary>
        public System.Windows.GridLength SlaStarWidth
        {
            get
            {
                if (IsClosed) return new System.Windows.GridLength(1, System.Windows.GridUnitType.Star);
                double p = Math.Max(0, Math.Min(100, SlaPercentLeft));
                if (p <= 0) return new System.Windows.GridLength(0, System.Windows.GridUnitType.Star);
                return new System.Windows.GridLength(p, System.Windows.GridUnitType.Star);
            }
        }

        public System.Windows.GridLength SlaRemainderStar
        {
            get
            {
                if (IsClosed) return new System.Windows.GridLength(0, System.Windows.GridUnitType.Star);
                double p = Math.Max(0, Math.Min(100, SlaPercentLeft));
                return new System.Windows.GridLength(Math.Max(0.01, 100 - p), System.Windows.GridUnitType.Star);
            }
        }

        private static string Shorten(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "—";
            var p = fullName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length >= 3) return p[0] + " " + p[1].Substring(0, 1) + ". " + p[2].Substring(0, 1) + ".";
            return fullName;
        }
    }
}
