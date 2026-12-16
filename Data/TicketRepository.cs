using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Data
{
    /// <summary>
    /// Работа с заявками. Чтение — через представление dbo.vw_TicketsFull.
    /// Запись — напрямую в dbo.Tickets с обязательной установкой
    /// SESSION_CONTEXT(CurrentUserId), чтобы триггеры аудита фиксировали автора.
    /// Поле TicketNumber — вычисляемое (PERSISTED), в INSERT/UPDATE не передаётся.
    /// </summary>
    public static class TicketRepository
    {
        private const string SelectView = @"
SELECT TicketId, TicketNumber, Title, Description, Status, Priority,
       CreatedAt, UpdatedAt, DeadlineAt, ClosedAt, IsOverdue,
       AuthorId, AuthorName, AuthorDepartment, AuthorRoom,
       AssigneeId, AssigneeName, CategoryId, CategoryName,
       EquipmentId, EquipmentInventoryNumber, EquipmentModelName, ResolutionComment
FROM dbo.vw_TicketsFull";

        public static List<TicketRow> LoadAll()
        {
            return Sql.Query(SelectView + " ORDER BY CreatedAt DESC", Map);
        }

        public static List<TicketRow> LoadForUser(int employeeId)
        {
            return Sql.Query(SelectView + " WHERE AuthorId = @e OR AssigneeId = @e ORDER BY CreatedAt DESC",
                             Map, Sql.P("@e", employeeId));
        }

        public static TicketRow LoadById(int id)
        {
            var list = Sql.Query(SelectView + " WHERE TicketId = @id", Map, Sql.P("@id", id));
            return list.Count > 0 ? list[0] : null;
        }

        public static List<TicketRow> LoadActive()
        {
            return Sql.Query(SelectView + " WHERE Status NOT IN (N'Решена', N'Закрыта') ORDER BY DeadlineAt", Map);
        }

        public static List<TicketRow> LoadCriticalAndOverdue(int top)
        {
            string sql = @"
SELECT TOP (" + top + @") * FROM (
    SELECT TicketId, TicketNumber, Title, Description, Status, Priority,
           CreatedAt, UpdatedAt, DeadlineAt, ClosedAt, IsOverdue,
           AuthorId, AuthorName, AuthorDepartment, AuthorRoom,
           AssigneeId, AssigneeName, CategoryId, CategoryName,
           EquipmentId, EquipmentInventoryNumber, EquipmentModelName, ResolutionComment
    FROM dbo.vw_TicketsFull
    WHERE Status NOT IN (N'Решена', N'Закрыта')
      AND (IsOverdue = 1 OR Priority = N'Критический')
) x
ORDER BY IsOverdue DESC,
         CASE Priority WHEN N'Критический' THEN 0 WHEN N'Высокий' THEN 1
                       WHEN N'Средний' THEN 2 ELSE 3 END,
         DeadlineAt ASC";
            return Sql.Query(sql, Map);
        }

        private static TicketRow Map(SqlDataReader r)
        {
            return new TicketRow
            {
                TicketId = Sql.GetInt(r, "TicketId"),
                TicketNumber = Sql.GetString(r, "TicketNumber"),
                Title = Sql.GetString(r, "Title"),
                Description = Sql.GetString(r, "Description"),
                Status = Sql.GetString(r, "Status"),
                Priority = Sql.GetString(r, "Priority"),
                CreatedAt = Sql.GetDateTime(r, "CreatedAt"),
                UpdatedAt = Sql.GetDateTime(r, "UpdatedAt"),
                DeadlineAt = Sql.GetDateTime(r, "DeadlineAt"),
                ClosedAt = Sql.GetDateTimeNull(r, "ClosedAt"),
                IsOverdue = Sql.GetBool(r, "IsOverdue"),
                AuthorId = Sql.GetInt(r, "AuthorId"),
                AuthorName = Sql.GetString(r, "AuthorName"),
                AuthorDepartment = Sql.GetString(r, "AuthorDepartment"),
                AuthorRoom = Sql.GetString(r, "AuthorRoom"),
                AssigneeId = Sql.GetIntNull(r, "AssigneeId"),
                AssigneeName = Sql.GetString(r, "AssigneeName"),
                CategoryId = Sql.GetInt(r, "CategoryId"),
                CategoryName = Sql.GetString(r, "CategoryName"),
                EquipmentId = Sql.GetIntNull(r, "EquipmentId"),
                EquipmentInventoryNumber = Sql.GetString(r, "EquipmentInventoryNumber"),
                EquipmentModelName = Sql.GetString(r, "EquipmentModelName"),
                ResolutionComment = Sql.GetString(r, "ResolutionComment")
            };
        }

        // ------------------------------ INSERT ------------------------------

        public sealed class TicketInput
        {
            public string Title;
            public string Description;
            public string Status;
            public string Priority;
            public DateTime CreatedAt;
            public DateTime DeadlineAt;
            public int AuthorId;
            public int? AssigneeId;
            public int CategoryId;
            public int? EquipmentId;
            public string ResolutionComment;
        }

        public static int Insert(TicketInput t, int currentUserId)
        {
            const string sql = @"
INSERT INTO dbo.Tickets
    (Title, Description, Status, Priority, CreatedAt, UpdatedAt, DeadlineAt,
     AuthorId, AssigneeId, CategoryId, EquipmentId, ResolutionComment)
VALUES
    (@Title, @Description, @Status, @Priority, @CreatedAt, @CreatedAt, @DeadlineAt,
     @AuthorId, @AssigneeId, @CategoryId, @EquipmentId, @ResolutionComment);
SELECT CAST(SCOPE_IDENTITY() AS INT);";

            using (var cn = Db.OpenConnection())
            using (var tx = cn.BeginTransaction())
            {
                Db.SetCurrentUserId(cn, tx, currentUserId);
                using (var cmd = new SqlCommand(sql, cn, tx))
                {
                    cmd.Parameters.Add(Sql.P("@Title", t.Title));
                    cmd.Parameters.Add(Sql.P("@Description", t.Description));
                    cmd.Parameters.Add(Sql.P("@Status", t.Status));
                    cmd.Parameters.Add(Sql.P("@Priority", t.Priority));
                    cmd.Parameters.Add(Sql.P("@CreatedAt", t.CreatedAt));
                    cmd.Parameters.Add(Sql.P("@DeadlineAt", t.DeadlineAt));
                    cmd.Parameters.Add(Sql.P("@AuthorId", t.AuthorId));
                    cmd.Parameters.Add(Sql.P("@AssigneeId", t.AssigneeId));
                    cmd.Parameters.Add(Sql.P("@CategoryId", t.CategoryId));
                    cmd.Parameters.Add(Sql.P("@EquipmentId", t.EquipmentId));
                    cmd.Parameters.Add(Sql.P("@ResolutionComment", t.ResolutionComment));
                    var id = cmd.ExecuteScalar();
                    tx.Commit();
                    return Convert.ToInt32(id);
                }
            }
        }

        // ------------------------------ UPDATE ------------------------------

        public static void Update(int ticketId, TicketInput t, int currentUserId)
        {
            const string sql = @"
UPDATE dbo.Tickets
SET Title             = @Title,
    Description       = @Description,
    Status            = @Status,
    Priority          = @Priority,
    CreatedAt         = @CreatedAt,
    DeadlineAt        = @DeadlineAt,
    AssigneeId        = @AssigneeId,
    CategoryId        = @CategoryId,
    EquipmentId       = @EquipmentId,
    ResolutionComment = @ResolutionComment
WHERE TicketId = @TicketId;";

            using (var cn = Db.OpenConnection())
            using (var tx = cn.BeginTransaction())
            {
                Db.SetCurrentUserId(cn, tx, currentUserId);
                using (var cmd = new SqlCommand(sql, cn, tx))
                {
                    cmd.Parameters.Add(Sql.P("@Title", t.Title));
                    cmd.Parameters.Add(Sql.P("@Description", t.Description));
                    cmd.Parameters.Add(Sql.P("@Status", t.Status));
                    cmd.Parameters.Add(Sql.P("@Priority", t.Priority));
                    cmd.Parameters.Add(Sql.P("@CreatedAt", t.CreatedAt));
                    cmd.Parameters.Add(Sql.P("@DeadlineAt", t.DeadlineAt));
                    cmd.Parameters.Add(Sql.P("@AssigneeId", t.AssigneeId));
                    cmd.Parameters.Add(Sql.P("@CategoryId", t.CategoryId));
                    cmd.Parameters.Add(Sql.P("@EquipmentId", t.EquipmentId));
                    cmd.Parameters.Add(Sql.P("@ResolutionComment", t.ResolutionComment));
                    cmd.Parameters.Add(Sql.P("@TicketId", ticketId));
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        /// <summary>Быстрая смена статуса через хранимую процедуру dbo.sp_UpdateTicketStatus.</summary>
        public static void UpdateStatus(int ticketId, string newStatus, int? assigneeId,
                                        string resolutionComment, int currentUserId)
        {
            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand("dbo.sp_UpdateTicketStatus", cn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add(Sql.P("@TicketId", ticketId));
                cmd.Parameters.Add(Sql.P("@NewStatus", newStatus));
                cmd.Parameters.Add(Sql.P("@AssigneeId", assigneeId));
                cmd.Parameters.Add(Sql.P("@ResolutionComment", resolutionComment));
                cmd.Parameters.Add(Sql.P("@CurrentUserId", currentUserId));
                cmd.ExecuteNonQuery();
            }
        }

        public static void Delete(int ticketId)
        {
            Sql.Execute("DELETE FROM dbo.Tickets WHERE TicketId = @id", Sql.P("@id", ticketId));
        }
    }
}
