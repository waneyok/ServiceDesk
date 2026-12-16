using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using ServiceDesk.Infrastructure;
using ServiceDesk.Models;

namespace ServiceDesk.Data
{
    /// <summary>Инвентарный учёт оборудования.</summary>
    public static class EquipmentRepository
    {
        private const string SelectBase = @"
SELECT  e.EquipmentId, e.InventoryNumber, e.EquipmentType, e.ModelName, e.SerialNumber,
        e.Status, e.AssignedToEmployeeId, emp.FullName AS AssignedToEmployeeName,
        e.Location, e.PurchaseDate, e.WarrantyUntil, e.Notes
FROM    dbo.Equipment e
LEFT JOIN dbo.Employees emp ON e.AssignedToEmployeeId = emp.EmployeeId";

        public static List<EquipmentRow> LoadAll()
        {
            return Sql.Query(SelectBase + " ORDER BY e.InventoryNumber", Map);
        }

        public static List<EquipmentRow> LoadAssignedTo(int employeeId)
        {
            return Sql.Query(SelectBase + " WHERE e.AssignedToEmployeeId = @id ORDER BY e.InventoryNumber",
                             Map, Sql.P("@id", employeeId));
        }

        public static EquipmentRow LoadById(int id)
        {
            var list = Sql.Query(SelectBase + " WHERE e.EquipmentId = @id", Map, Sql.P("@id", id));
            return list.Count > 0 ? list[0] : null;
        }

        private static EquipmentRow Map(SqlDataReader r)
        {
            return new EquipmentRow
            {
                EquipmentId = Sql.GetInt(r, "EquipmentId"),
                InventoryNumber = Sql.GetString(r, "InventoryNumber"),
                EquipmentType = Sql.GetString(r, "EquipmentType"),
                ModelName = Sql.GetString(r, "ModelName"),
                SerialNumber = Sql.GetString(r, "SerialNumber"),
                Status = Sql.GetString(r, "Status"),
                AssignedToEmployeeId = Sql.GetIntNull(r, "AssignedToEmployeeId"),
                AssignedToEmployeeName = Sql.GetString(r, "AssignedToEmployeeName"),
                Location = Sql.GetString(r, "Location"),
                PurchaseDate = Sql.GetDateTimeNull(r, "PurchaseDate"),
                WarrantyUntil = Sql.GetDateTimeNull(r, "WarrantyUntil"),
                Notes = Sql.GetString(r, "Notes")
            };
        }

        public static int Insert(string inventoryNumber, string equipmentType, string modelName, string serialNumber,
                                 string status, int? assignedTo, string location,
                                 DateTime? purchaseDate, DateTime? warrantyUntil, string notes)
        {
            const string sql = @"
INSERT INTO dbo.Equipment
    (InventoryNumber, EquipmentType, ModelName, SerialNumber, Status,
     AssignedToEmployeeId, Location, PurchaseDate, WarrantyUntil, Notes)
VALUES
    (@Inv, @Type, @Model, @Serial, @Status, @Assigned, @Location, @Purchase, @Warranty, @Notes);
SELECT CAST(SCOPE_IDENTITY() AS INT);";

            return Sql.Scalar<int>(sql,
                Sql.P("@Inv", inventoryNumber),
                Sql.P("@Type", equipmentType),
                Sql.P("@Model", modelName),
                Sql.P("@Serial", serialNumber),
                Sql.P("@Status", status),
                Sql.P("@Assigned", assignedTo),
                Sql.P("@Location", location),
                Sql.P("@Purchase", purchaseDate.HasValue ? (object)purchaseDate.Value.Date : null),
                Sql.P("@Warranty", warrantyUntil.HasValue ? (object)warrantyUntil.Value.Date : null),
                Sql.P("@Notes", notes));
        }

        public static void Update(int equipmentId, string inventoryNumber, string equipmentType, string modelName,
                                  string serialNumber, string status, int? assignedTo, string location,
                                  DateTime? purchaseDate, DateTime? warrantyUntil, string notes)
        {
            const string sql = @"
UPDATE dbo.Equipment
SET InventoryNumber      = @Inv,
    EquipmentType        = @Type,
    ModelName            = @Model,
    SerialNumber         = @Serial,
    Status               = @Status,
    AssignedToEmployeeId = @Assigned,
    Location             = @Location,
    PurchaseDate         = @Purchase,
    WarrantyUntil        = @Warranty,
    Notes                = @Notes
WHERE EquipmentId = @Id;";

            Sql.Execute(sql,
                Sql.P("@Inv", inventoryNumber),
                Sql.P("@Type", equipmentType),
                Sql.P("@Model", modelName),
                Sql.P("@Serial", serialNumber),
                Sql.P("@Status", status),
                Sql.P("@Assigned", assignedTo),
                Sql.P("@Location", location),
                Sql.P("@Purchase", purchaseDate.HasValue ? (object)purchaseDate.Value.Date : null),
                Sql.P("@Warranty", warrantyUntil.HasValue ? (object)warrantyUntil.Value.Date : null),
                Sql.P("@Notes", notes),
                Sql.P("@Id", equipmentId));
        }

        public static void Delete(int equipmentId)
        {
            Sql.Execute("DELETE FROM dbo.Equipment WHERE EquipmentId = @id", Sql.P("@id", equipmentId));
        }

        public static int CountUsedInTickets(int equipmentId)
        {
            return Sql.Scalar<int>("SELECT COUNT(*) FROM dbo.Tickets WHERE EquipmentId = @id",
                                   Sql.P("@id", equipmentId));
        }

        public static List<string> LoadTypes()
        {
            return Sql.Query("SELECT DISTINCT EquipmentType FROM dbo.Equipment WHERE EquipmentType IS NOT NULL ORDER BY EquipmentType",
                             r => Sql.GetString(r, "EquipmentType"));
        }
    }
}

