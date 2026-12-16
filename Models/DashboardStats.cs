using System;
using System.Collections.Generic;

namespace ServiceDesk.Models
{
    /// <summary>Сводные показатели для дашборда и панели аналитики.</summary>
    public class DashboardStats
    {
        public int TotalTickets { get; set; }
        public int NewTickets { get; set; }
        public int InProgressTickets { get; set; }
        public int WaitingTickets { get; set; }
        public int ResolvedTickets { get; set; }
        public int ClosedTickets { get; set; }
        public int OverdueTickets { get; set; }
        public int CriticalTickets { get; set; }
        public int UnassignedTickets { get; set; }

        /// <summary>Закрытые заявки, исполненные в срок (ClosedAt/DeadlineAt).</summary>
        public int ClosedOnTime { get; set; }

        /// <summary>Закрытые заявки, исполненные с нарушением SLA.</summary>
        public int ClosedOverdue { get; set; }

        public int TotalEquipment { get; set; }
        public int EquipmentInUse { get; set; }
        public int EquipmentInStock { get; set; }
        public int EquipmentInRepair { get; set; }
        public int EquipmentWrittenOff { get; set; }

        public int TotalEmployees { get; set; }
        public int ActiveEmployees { get; set; }

        public List<KeyValuePair<string, int>> ByPriority { get; set; }
        public List<KeyValuePair<string, int>> ByStatus { get; set; }
        public List<KeyValuePair<string, int>> ByCategory { get; set; }
        public List<KeyValuePair<string, int>> EquipmentByType { get; set; }
        public List<KeyValuePair<string, int>> TicketsPerDay { get; set; }

        public DashboardStats()
        {
            ByPriority = new List<KeyValuePair<string, int>>();
            ByStatus = new List<KeyValuePair<string, int>>();
            ByCategory = new List<KeyValuePair<string, int>>();
            EquipmentByType = new List<KeyValuePair<string, int>>();
            TicketsPerDay = new List<KeyValuePair<string, int>>();
        }

        public int OpenTickets
        {
            get { return NewTickets + InProgressTickets + WaitingTickets; }
        }

        public int ResolvedOrClosed
        {
            get { return ResolvedTickets + ClosedTickets; }
        }

        /// <summary>Процент заявок, исполненных в срок (от всех закрытых).</summary>
        public int SlaCompliancePercent
        {
            get
            {
                int closed = ClosedOnTime + ClosedOverdue;
                if (closed <= 0) return 100;
                return (int)Math.Round(ClosedOnTime * 100.0 / closed);
            }
        }

        public int EquipmentPercent(int value)
        {
            if (TotalEquipment <= 0) return 0;
            return (int)Math.Round(value * 100.0 / TotalEquipment);
        }
    }
}
