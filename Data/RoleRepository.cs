using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Data
{
    /// <summary>Справочник ролей доступа.</summary>
    public static class RoleRepository
    {
        private const string SelectBase = @"
SELECT  r.RoleId, r.RoleName, r.Description,
        (SELECT COUNT(*) FROM dbo.Employees e WHERE e.RoleId = r.RoleId) AS EmployeesCount
FROM    dbo.Roles r";

        public static List<RoleRow> LoadAll()
        {
            return Sql.Query(SelectBase + " ORDER BY r.RoleId", Map);
        }

        private static RoleRow Map(SqlDataReader r)
        {
            return new RoleRow
            {
                RoleId = Sql.GetInt(r, "RoleId"),
                RoleName = Sql.GetString(r, "RoleName"),
                Description = Sql.GetString(r, "Description"),
                EmployeesCount = Sql.GetInt(r, "EmployeesCount")
            };
        }

        public static List<LookupItem> LoadLookup()
        {
            return Sql.Query("SELECT RoleId, RoleName FROM dbo.Roles ORDER BY RoleId",
                             r => new LookupItem(Sql.GetInt(r, "RoleId"), Sql.GetString(r, "RoleName")));
        }

        public static int Insert(string name, string description)
        {
            return Sql.Scalar<int>(
                @"INSERT INTO dbo.Roles (RoleName, Description) VALUES (@name, @descr);
                  SELECT CAST(SCOPE_IDENTITY() AS INT);",
                Sql.P("@name", name), Sql.P("@descr", description));
        }

        public static void Update(int id, string name, string description)
        {
            Sql.Execute("UPDATE dbo.Roles SET RoleName = @name, Description = @descr WHERE RoleId = @id",
                Sql.P("@name", name), Sql.P("@descr", description), Sql.P("@id", id));
        }

        public static void Delete(int id)
        {
            Sql.Execute("DELETE FROM dbo.Roles WHERE RoleId = @id", Sql.P("@id", id));
        }
    }
}

