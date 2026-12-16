using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Data
{
    /// <summary>Журнал аудита изменений заявок.</summary>
    public static class AuditRepository
    {
        private const string SelectBase = @"
SELECT  a.LogId, a.TicketId, t.TicketNumber, t.Title AS TicketTitle,
        a.ChangedByEmployeeId, e.FullName AS EmployeeName,
        a.ActionType, a.OldValue, a.NewValue, a.ChangedAt, a.Details
FROM    dbo.AuditLog a
INNER JOIN dbo.Tickets t ON a.TicketId = t.TicketId
LEFT JOIN dbo.Employees e ON a.ChangedByEmployeeId = e.EmployeeId";

        public static List<AuditRow> LoadAll()
        {
            return Sql.Query(SelectBase + " ORDER BY a.ChangedAt DESC, a.LogId DESC", Map);
        }

        public static List<AuditRow> LoadRecent(int top)
        {
            if (top <= 0) top = 10;
            string sql = "SELECT TOP (" + top + ") * FROM (" + SelectBase + ") x ORDER BY ChangedAt DESC, LogId DESC";
            return Sql.Query(sql, Map);
        }

        public static List<AuditRow> LoadForTicket(int ticketId)
        {
            return Sql.Query(SelectBase + " WHERE a.TicketId = @id ORDER BY a.ChangedAt DESC, a.LogId DESC",
                             Map, Sql.P("@id", ticketId));
        }

        private static AuditRow Map(SqlDataReader r)
        {
            return new AuditRow
            {
                LogId = Sql.GetLong(r, "LogId"),
                TicketId = Sql.GetInt(r, "TicketId"),
                TicketNumber = Sql.GetString(r, "TicketNumber"),
                TicketTitle = Sql.GetString(r, "TicketTitle"),
                ChangedByEmployeeId = Sql.GetIntNull(r, "ChangedByEmployeeId"),
                EmployeeName = Sql.GetString(r, "EmployeeName"),
                ActionType = Sql.GetString(r, "ActionType"),
                OldValue = Sql.GetString(r, "OldValue"),
                NewValue = Sql.GetString(r, "NewValue"),
                ChangedAt = Sql.GetDateTime(r, "ChangedAt"),
                Details = Sql.GetString(r, "Details")
            };
        }

        public static List<string> LoadActionTypes()
        {
            return Sql.Query(
                "SELECT DISTINCT ActionType FROM dbo.AuditLog WHERE ActionType IS NOT NULL ORDER BY ActionType",
                r => Sql.GetString(r, "ActionType"));
        }

        public static int Count()
        {
            return Sql.Scalar<int>("SELECT COUNT(*) FROM dbo.AuditLog");
        }
    }
}

