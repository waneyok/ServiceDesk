using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Data
{
    /// <summary>Сводная статистика дашборда (dbo.sp_GetDashboardStats + агрегаты).</summary>
    public static class DashboardRepository
    {
        public static DashboardStats Load()
        {
            var stats = new DashboardStats();

            // 1. Хранимая процедура (базовые счётчики).
            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand("dbo.sp_GetDashboardStats", cn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        stats.NewTickets = Sql.GetInt(r, "NewTicketsCount");
                        stats.InProgressTickets = Sql.GetInt(r, "InProgressTicketsCount");
                        stats.OverdueTickets = Sql.GetInt(r, "OverdueSlaCount");
                        stats.EquipmentInStock = Sql.GetInt(r, "FreeEquipmentCount");
                    }
                }
            }

            // 2. Полные счётчики заявок.
            const string ticketAgg = @"
SELECT
    COUNT(*)                                                                       AS Total,
    SUM(CASE WHEN Status = N'Новая'    THEN 1 ELSE 0 END)                          AS NewCnt,
    SUM(CASE WHEN Status = N'В работе' THEN 1 ELSE 0 END)                          AS InProgressCnt,
    SUM(CASE WHEN Status = N'Ожидает'  THEN 1 ELSE 0 END)                          AS WaitingCnt,
    SUM(CASE WHEN Status = N'Решена'   THEN 1 ELSE 0 END)                          AS ResolvedCnt,
    SUM(CASE WHEN Status = N'Закрыта'  THEN 1 ELSE 0 END)                          AS ClosedCnt,
    SUM(CASE WHEN Status NOT IN (N'Решена', N'Закрыта') AND DeadlineAt < SYSDATETIME()
             THEN 1 ELSE 0 END)                                                    AS OverdueCnt,
    SUM(CASE WHEN Status NOT IN (N'Решена', N'Закрыта') AND Priority = N'Критический'
             THEN 1 ELSE 0 END)                                                    AS CriticalCnt,
    SUM(CASE WHEN Status NOT IN (N'Решена', N'Закрыта') AND AssigneeId IS NULL
             THEN 1 ELSE 0 END)                                                    AS UnassignedCnt,
    SUM(CASE WHEN Status IN (N'Решена', N'Закрыта')
                  AND COALESCE(ClosedAt, UpdatedAt) <= DeadlineAt
             THEN 1 ELSE 0 END)                                                    AS ClosedOnTimeCnt,
    SUM(CASE WHEN Status IN (N'Решена', N'Закрыта')
                  AND COALESCE(ClosedAt, UpdatedAt) > DeadlineAt
             THEN 1 ELSE 0 END)                                                    AS ClosedOverdueCnt
FROM dbo.Tickets;";

            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(ticketAgg, cn))
            using (var r = cmd.ExecuteReader())
            {
                if (r.Read())
                {
                    stats.TotalTickets = Nz(Sql.GetInt(r, "Total"));
                    stats.NewTickets = Nz(Sql.GetInt(r, "NewCnt"));
                    stats.InProgressTickets = Nz(Sql.GetInt(r, "InProgressCnt"));
                    stats.WaitingTickets = Nz(Sql.GetInt(r, "WaitingCnt"));
                    stats.ResolvedTickets = Nz(Sql.GetInt(r, "ResolvedCnt"));
                    stats.ClosedTickets = Nz(Sql.GetInt(r, "ClosedCnt"));
                    stats.OverdueTickets = Nz(Sql.GetInt(r, "OverdueCnt"));
                    stats.CriticalTickets = Nz(Sql.GetInt(r, "CriticalCnt"));
                    stats.UnassignedTickets = Nz(Sql.GetInt(r, "UnassignedCnt"));
                    stats.ClosedOnTime = Nz(Sql.GetInt(r, "ClosedOnTimeCnt"));
                    stats.ClosedOverdue = Nz(Sql.GetInt(r, "ClosedOverdueCnt"));
                }
            }

            // 3. Оборудование по статусам.
            const string eqAgg = @"
SELECT
    COUNT(*)                                                     AS Total,
    SUM(CASE WHEN Status = N'В работе' THEN 1 ELSE 0 END)         AS InUse,
    SUM(CASE WHEN Status = N'На складе' THEN 1 ELSE 0 END)        AS InStock,
    SUM(CASE WHEN Status = N'В ремонте' THEN 1 ELSE 0 END)        AS InRepair,
    SUM(CASE WHEN Status = N'Списано'  THEN 1 ELSE 0 END)         AS WrittenOff
FROM dbo.Equipment;";

            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(eqAgg, cn))
            using (var r = cmd.ExecuteReader())
            {
                if (r.Read())
                {
                    stats.TotalEquipment = Nz(Sql.GetInt(r, "Total"));
                    stats.EquipmentInUse = Nz(Sql.GetInt(r, "InUse"));
                    stats.EquipmentInStock = Nz(Sql.GetInt(r, "InStock"));
                    stats.EquipmentInRepair = Nz(Sql.GetInt(r, "InRepair"));
                    stats.EquipmentWrittenOff = Nz(Sql.GetInt(r, "WrittenOff"));
                }
            }

            // 4. Сотрудники.
            stats.TotalEmployees = Sql.Scalar<int>("SELECT COUNT(*) FROM dbo.Employees");
            stats.ActiveEmployees = Sql.Scalar<int>("SELECT COUNT(*) FROM dbo.Employees WHERE IsActive = 1");

            // 5. Разбивки.
            stats.ByStatus = LoadBreakdown("SELECT Status AS K, COUNT(*) AS C FROM dbo.Tickets GROUP BY Status");
            stats.ByPriority = LoadBreakdown("SELECT Priority AS K, COUNT(*) AS C FROM dbo.Tickets GROUP BY Priority");
            stats.ByCategory = LoadBreakdown(@"
SELECT c.CategoryName AS K, COUNT(t.TicketId) AS C
FROM dbo.TicketCategories c
LEFT JOIN dbo.Tickets t ON t.CategoryId = c.CategoryId
GROUP BY c.CategoryName
ORDER BY COUNT(t.TicketId) DESC");
            stats.EquipmentByType = LoadBreakdown(@"
SELECT EquipmentType AS K, COUNT(*) AS C FROM dbo.Equipment GROUP BY EquipmentType ORDER BY COUNT(*) DESC");

            stats.TicketsPerDay = LoadBreakdown(@"
SELECT CONVERT(NVARCHAR(10), CreatedAt, 104) AS K, COUNT(*) AS C
FROM dbo.Tickets
WHERE CreatedAt >= DATEADD(DAY, -6, CAST(SYSDATETIME() AS DATE))
GROUP BY CONVERT(NVARCHAR(10), CreatedAt, 104)
ORDER BY MIN(CreatedAt)");

            return stats;
        }

        private static List<KeyValuePair<string, int>> LoadBreakdown(string sql)
        {
            var list = new List<KeyValuePair<string, int>>();
            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(sql, cn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    string k = r.IsDBNull(0) ? "—" : r.GetValue(0).ToString();
                    int c = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                    list.Add(new KeyValuePair<string, int>(k, c));
                }
            }
            return list;
        }

        /// <summary>Статистика только по заявкам конкретного автора (роль «Сотрудник офиса»).</summary>
        public static DashboardStats LoadForAuthor(int employeeId)
        {
            var stats = new DashboardStats();

            const string ticketAgg = @"
SELECT
    COUNT(*)                                                                       AS Total,
    SUM(CASE WHEN Status = N'Новая'    THEN 1 ELSE 0 END)                          AS NewCnt,
    SUM(CASE WHEN Status = N'В работе' THEN 1 ELSE 0 END)                          AS InProgressCnt,
    SUM(CASE WHEN Status = N'Ожидает'  THEN 1 ELSE 0 END)                          AS WaitingCnt,
    SUM(CASE WHEN Status = N'Решена'   THEN 1 ELSE 0 END)                          AS ResolvedCnt,
    SUM(CASE WHEN Status = N'Закрыта'  THEN 1 ELSE 0 END)                          AS ClosedCnt,
    SUM(CASE WHEN Status NOT IN (N'Решена', N'Закрыта') AND DeadlineAt < SYSDATETIME()
             THEN 1 ELSE 0 END)                                                    AS OverdueCnt,
    SUM(CASE WHEN Status NOT IN (N'Решена', N'Закрыта') AND Priority = N'Критический'
             THEN 1 ELSE 0 END)                                                    AS CriticalCnt,
    SUM(CASE WHEN Status NOT IN (N'Решена', N'Закрыта') AND AssigneeId IS NULL
             THEN 1 ELSE 0 END)                                                    AS UnassignedCnt,
    SUM(CASE WHEN Status IN (N'Решена', N'Закрыта')
                  AND COALESCE(ClosedAt, UpdatedAt) <= DeadlineAt
             THEN 1 ELSE 0 END)                                                    AS ClosedOnTimeCnt,
    SUM(CASE WHEN Status IN (N'Решена', N'Закрыта')
                  AND COALESCE(ClosedAt, UpdatedAt) > DeadlineAt
             THEN 1 ELSE 0 END)                                                    AS ClosedOverdueCnt
FROM dbo.Tickets
WHERE AuthorId = @author;";

            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(ticketAgg, cn))
            {
                cmd.Parameters.Add(Sql.P("@author", employeeId));
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        stats.TotalTickets = Nz(Sql.GetInt(r, "Total"));
                        stats.NewTickets = Nz(Sql.GetInt(r, "NewCnt"));
                        stats.InProgressTickets = Nz(Sql.GetInt(r, "InProgressCnt"));
                        stats.WaitingTickets = Nz(Sql.GetInt(r, "WaitingCnt"));
                        stats.ResolvedTickets = Nz(Sql.GetInt(r, "ResolvedCnt"));
                        stats.ClosedTickets = Nz(Sql.GetInt(r, "ClosedCnt"));
                        stats.OverdueTickets = Nz(Sql.GetInt(r, "OverdueCnt"));
                        stats.CriticalTickets = Nz(Sql.GetInt(r, "CriticalCnt"));
                        stats.UnassignedTickets = Nz(Sql.GetInt(r, "UnassignedCnt"));
                        stats.ClosedOnTime = Nz(Sql.GetInt(r, "ClosedOnTimeCnt"));
                        stats.ClosedOverdue = Nz(Sql.GetInt(r, "ClosedOverdueCnt"));
                    }
                }
            }

            // Инвентарь — только закреплённый за сотрудником.
            const string eqAgg = @"
SELECT
    COUNT(*)                                                     AS Total,
    SUM(CASE WHEN Status = N'В работе' THEN 1 ELSE 0 END)         AS InUse,
    SUM(CASE WHEN Status = N'На складе' THEN 1 ELSE 0 END)        AS InStock,
    SUM(CASE WHEN Status = N'В ремонте' THEN 1 ELSE 0 END)        AS InRepair,
    SUM(CASE WHEN Status = N'Списано'  THEN 1 ELSE 0 END)         AS WrittenOff
FROM dbo.Equipment
WHERE AssignedToEmployeeId = @author;";

            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(eqAgg, cn))
            {
                cmd.Parameters.Add(Sql.P("@author", employeeId));
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        stats.TotalEquipment = Nz(Sql.GetInt(r, "Total"));
                        stats.EquipmentInUse = Nz(Sql.GetInt(r, "InUse"));
                        stats.EquipmentInStock = Nz(Sql.GetInt(r, "InStock"));
                        stats.EquipmentInRepair = Nz(Sql.GetInt(r, "InRepair"));
                        stats.EquipmentWrittenOff = Nz(Sql.GetInt(r, "WrittenOff"));
                    }
                }
            }

            stats.TotalEmployees = 1;
            stats.ActiveEmployees = 1;

            stats.ByStatus = LoadBreakdownForAuthor(
                "SELECT Status AS K, COUNT(*) AS C FROM dbo.Tickets WHERE AuthorId = @author GROUP BY Status",
                employeeId);
            stats.ByPriority = LoadBreakdownForAuthor(
                "SELECT Priority AS K, COUNT(*) AS C FROM dbo.Tickets WHERE AuthorId = @author GROUP BY Priority",
                employeeId);
            stats.ByCategory = LoadBreakdownForAuthor(@"
SELECT c.CategoryName AS K, COUNT(t.TicketId) AS C
FROM dbo.TicketCategories c
LEFT JOIN dbo.Tickets t ON t.CategoryId = c.CategoryId AND t.AuthorId = @author
GROUP BY c.CategoryName
ORDER BY COUNT(t.TicketId) DESC", employeeId);
            stats.EquipmentByType = LoadBreakdownForAuthor(@"
SELECT EquipmentType AS K, COUNT(*) AS C FROM dbo.Equipment
WHERE AssignedToEmployeeId = @author GROUP BY EquipmentType", employeeId);
            stats.TicketsPerDay = LoadBreakdownForAuthor(@"
SELECT CONVERT(NVARCHAR(10), CreatedAt, 104) AS K, COUNT(*) AS C
FROM dbo.Tickets
WHERE AuthorId = @author
  AND CreatedAt >= DATEADD(DAY, -6, CAST(SYSDATETIME() AS DATE))
GROUP BY CONVERT(NVARCHAR(10), CreatedAt, 104)
ORDER BY MIN(CreatedAt)", employeeId);

            return stats;
        }

        private static List<KeyValuePair<string, int>> LoadBreakdownForAuthor(string sql, int employeeId)
        {
            var list = new List<KeyValuePair<string, int>>();
            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.Add(Sql.P("@author", employeeId));
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string k = r.IsDBNull(0) ? "—" : r.GetValue(0).ToString();
                        int c = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                        list.Add(new KeyValuePair<string, int>(k, c));
                    }
                }
            }
            return list;
        }

        private static int Nz(int v) { return v < 0 ? 0 : v; }
    }
}

