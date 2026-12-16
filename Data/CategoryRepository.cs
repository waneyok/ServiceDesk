using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Data
{
    /// <summary>Справочник категорий заявок и нормативов SLA.</summary>
    public static class CategoryRepository
    {
        private const string SelectBase = @"
SELECT  c.CategoryId, c.CategoryName, c.DefaultSlaHours,
        (SELECT COUNT(*) FROM dbo.Tickets t WHERE t.CategoryId = c.CategoryId) AS TicketsCount
FROM    dbo.TicketCategories c";

        public static List<CategoryRow> LoadAll()
        {
            return Sql.Query(SelectBase + " ORDER BY c.CategoryName", Map);
        }

        private static CategoryRow Map(SqlDataReader r)
        {
            return new CategoryRow
            {
                CategoryId = Sql.GetInt(r, "CategoryId"),
                CategoryName = Sql.GetString(r, "CategoryName"),
                DefaultSlaHours = Sql.GetInt(r, "DefaultSlaHours"),
                TicketsCount = Sql.GetInt(r, "TicketsCount")
            };
        }

        public static List<LookupItem> LoadLookup()
        {
            return Sql.Query(
                @"SELECT CategoryId, CategoryName, DefaultSlaHours
                  FROM dbo.TicketCategories ORDER BY CategoryName",
                r => new LookupItem(Sql.GetInt(r, "CategoryId"), Sql.GetString(r, "CategoryName")));
        }

        public static int Insert(string name, int slaHours)
        {
            return Sql.Scalar<int>(
                @"INSERT INTO dbo.TicketCategories (CategoryName, DefaultSlaHours)
                  VALUES (@name, @sla); SELECT CAST(SCOPE_IDENTITY() AS INT);",
                Sql.P("@name", name), Sql.P("@sla", slaHours));
        }

        public static void Update(int id, string name, int slaHours)
        {
            Sql.Execute("UPDATE dbo.TicketCategories SET CategoryName = @name, DefaultSlaHours = @sla WHERE CategoryId = @id",
                Sql.P("@name", name), Sql.P("@sla", slaHours), Sql.P("@id", id));
        }

        public static void Delete(int id)
        {
            Sql.Execute("DELETE FROM dbo.TicketCategories WHERE CategoryId = @id", Sql.P("@id", id));
        }

        public static int GetSlaHours(int categoryId)
        {
            int v = Sql.Scalar<int>("SELECT DefaultSlaHours FROM dbo.TicketCategories WHERE CategoryId = @id",
                                    Sql.P("@id", categoryId));
            return v > 0 ? v : 24;
        }
    }
}

