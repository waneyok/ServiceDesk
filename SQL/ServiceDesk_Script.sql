/* ============================================================================
   Проект: ИС «ServiceDesk» — АРМ системного администратора (ПАО «Ростелеком»)
   СУБД:   Microsoft SQL Server 2019 / 2022
   Описание: Создание БД (3НФ), индексов, триггеров аудита, представлений,
             хранимых процедур и наполнение тестовыми данными.
   ============================================================================ */

USE master;
GO

-- Пересоздание БД при повторном запуске скрипта (для чистой установки)
IF DB_ID(N'ServiceDeskRostelecom') IS NOT NULL
BEGIN
    ALTER DATABASE ServiceDeskRostelecom SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE ServiceDeskRostelecom;
END
GO

CREATE DATABASE ServiceDeskRostelecom;
GO

USE ServiceDeskRostelecom;
GO

/* ============================================================================
   1. СОЗДАНИЕ ТАБЛИЦ (3-Я НОРМАЛЬНАЯ ФОРМА)
   ============================================================================ */

-- 1.1. Роли пользователей в системе
CREATE TABLE dbo.Roles (
    RoleId      INT IDENTITY(1,1) NOT NULL,
    RoleName    NVARCHAR(50)      NOT NULL,
    Description NVARCHAR(250)     NULL,
    CONSTRAINT PK_Roles PRIMARY KEY CLUSTERED (RoleId),
    CONSTRAINT UQ_Roles_RoleName UNIQUE (RoleName)
);
GO

-- 1.2. Сотрудники офиса и ИТ-специалисты
CREATE TABLE dbo.Employees (
    EmployeeId    INT IDENTITY(1,1) NOT NULL,
    FullName      NVARCHAR(120)     NOT NULL,
    Department    NVARCHAR(100)     NOT NULL,
    Position      NVARCHAR(100)     NOT NULL,
    OfficeRoom    NVARCHAR(20)      NULL,
    PhoneInternal NVARCHAR(20)      NULL,
    Email         NVARCHAR(100)     NULL,
    Login         NVARCHAR(50)      NOT NULL,
    PasswordHash  NVARCHAR(256)     NOT NULL,
    RoleId        INT               NOT NULL,
    IsActive      BIT               NOT NULL CONSTRAINT DF_Employees_IsActive DEFAULT (1),
    CreatedAt     DATETIME2(0)      NOT NULL CONSTRAINT DF_Employees_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT PK_Employees PRIMARY KEY CLUSTERED (EmployeeId),
    CONSTRAINT UQ_Employees_Login UNIQUE (Login),
    CONSTRAINT FK_Employees_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId)
);
GO

-- 1.3. Инвентарный учёт оборудования и оргтехники
CREATE TABLE dbo.Equipment (
    EquipmentId          INT IDENTITY(1,1) NOT NULL,
    InventoryNumber      NVARCHAR(30)      NOT NULL,
    EquipmentType        NVARCHAR(60)      NOT NULL,
    ModelName            NVARCHAR(120)     NOT NULL,
    SerialNumber         NVARCHAR(80)      NULL,
    Status               NVARCHAR(30)      NOT NULL CONSTRAINT DF_Equipment_Status DEFAULT (N'На складе'),
    AssignedToEmployeeId INT               NULL,
    Location             NVARCHAR(100)     NULL,
    PurchaseDate         DATE              NULL,
    WarrantyUntil        DATE              NULL,
    Notes                NVARCHAR(500)     NULL,
    CONSTRAINT PK_Equipment PRIMARY KEY CLUSTERED (EquipmentId),
    CONSTRAINT UQ_Equipment_InventoryNumber UNIQUE (InventoryNumber),
    CONSTRAINT CK_Equipment_Status CHECK (Status IN (N'В работе', N'На складе', N'В ремонте', N'Списано')),
    CONSTRAINT FK_Equipment_Employees FOREIGN KEY (AssignedToEmployeeId) 
        REFERENCES dbo.Employees(EmployeeId) ON DELETE SET NULL
);
GO

-- 1.4. Категории заявок и нормативы SLA (в часах)
CREATE TABLE dbo.TicketCategories (
    CategoryId      INT IDENTITY(1,1) NOT NULL,
    CategoryName    NVARCHAR(100)     NOT NULL,
    DefaultSlaHours INT               NOT NULL CONSTRAINT DF_TicketCategories_SLA DEFAULT (24),
    CONSTRAINT PK_TicketCategories PRIMARY KEY CLUSTERED (CategoryId),
    CONSTRAINT UQ_TicketCategories_Name UNIQUE (CategoryName),
    CONSTRAINT CK_TicketCategories_SLA CHECK (DefaultSlaHours > 0)
);
GO

-- 1.5. Заявки технической поддержки (Service Desk)
CREATE TABLE dbo.Tickets (
    TicketId          INT IDENTITY(1,1) NOT NULL,
    TicketNumber      AS (N'SD-' + RIGHT(N'00000' + CAST(TicketId AS NVARCHAR(10)), 5)) PERSISTED,
    Title             NVARCHAR(150)     NOT NULL,
    Description       NVARCHAR(MAX)     NOT NULL,
    Status            NVARCHAR(25)      NOT NULL CONSTRAINT DF_Tickets_Status DEFAULT (N'Новая'),
    Priority          NVARCHAR(20)      NOT NULL CONSTRAINT DF_Tickets_Priority DEFAULT (N'Средний'),
    CreatedAt         DATETIME2(0)      NOT NULL CONSTRAINT DF_Tickets_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt         DATETIME2(0)      NOT NULL CONSTRAINT DF_Tickets_UpdatedAt DEFAULT (SYSDATETIME()),
    DeadlineAt        DATETIME2(0)      NOT NULL,
    ClosedAt          DATETIME2(0)      NULL,
    AuthorId          INT               NOT NULL,
    AssigneeId        INT               NULL,
    CategoryId        INT               NOT NULL,
    EquipmentId       INT               NULL,
    ResolutionComment NVARCHAR(1000)    NULL,
    CONSTRAINT PK_Tickets PRIMARY KEY CLUSTERED (TicketId),
    CONSTRAINT CK_Tickets_Status CHECK (Status IN (N'Новая', N'В работе', N'Ожидает', N'Решена', N'Закрыта')),
    CONSTRAINT CK_Tickets_Priority CHECK (Priority IN (N'Низкий', N'Средний', N'Высокий', N'Критический')),
    CONSTRAINT FK_Tickets_Author FOREIGN KEY (AuthorId) REFERENCES dbo.Employees(EmployeeId),
    CONSTRAINT FK_Tickets_Assignee FOREIGN KEY (AssigneeId) REFERENCES dbo.Employees(EmployeeId),
    CONSTRAINT FK_Tickets_Category FOREIGN KEY (CategoryId) REFERENCES dbo.TicketCategories(CategoryId),
    CONSTRAINT FK_Tickets_Equipment FOREIGN KEY (EquipmentId) REFERENCES dbo.Equipment(EquipmentId) ON DELETE SET NULL
);
GO

-- 1.6. Журнал аудита изменений (безопасность и трассировка действий)
CREATE TABLE dbo.AuditLog (
    LogId               BIGINT IDENTITY(1,1) NOT NULL,
    TicketId            INT                  NOT NULL,
    ChangedByEmployeeId INT                  NULL,
    ActionType          NVARCHAR(50)         NOT NULL,
    OldValue            NVARCHAR(200)        NULL,
    NewValue            NVARCHAR(200)        NULL,
    ChangedAt           DATETIME2(0)         NOT NULL CONSTRAINT DF_AuditLog_ChangedAt DEFAULT (SYSDATETIME()),
    Details             NVARCHAR(500)        NULL,
    CONSTRAINT PK_AuditLog PRIMARY KEY CLUSTERED (LogId),
    CONSTRAINT FK_AuditLog_Tickets FOREIGN KEY (TicketId) REFERENCES dbo.Tickets(TicketId) ON DELETE CASCADE,
    CONSTRAINT FK_AuditLog_Employees FOREIGN KEY (ChangedByEmployeeId) REFERENCES dbo.Employees(EmployeeId)
);
GO

/* ============================================================================
   2. ИНДЕКСЫ ДЛЯ ОПТИМИЗАЦИИ ВЫБОРОК
   ============================================================================ */

-- Ускорение фильтрации заявок по статусу и сортировки по дате создания в DataGrid
CREATE NONCLUSTERED INDEX IX_Tickets_Status_CreatedAt
ON dbo.Tickets (Status, CreatedAt DESC)
INCLUDE (Title, Priority, DeadlineAt, AuthorId, AssigneeId, CategoryId);
GO

-- Фильтрованный индекс только по активным заявкам для мгновенного расчёта просрочек SLA
CREATE NONCLUSTERED INDEX IX_Tickets_Active_DeadlineAt
ON dbo.Tickets (DeadlineAt)
WHERE Status <> N'Решена' AND Status <> N'Закрыта';
GO

-- Ускорение поиска оборудования по статусу
CREATE NONCLUSTERED INDEX IX_Equipment_Status
ON dbo.Equipment (Status)
INCLUDE (InventoryNumber, EquipmentType, ModelName, AssignedToEmployeeId);
GO

-- Ускорение загрузки истории изменений по конкретной заявке
CREATE NONCLUSTERED INDEX IX_AuditLog_TicketId_ChangedAt
ON dbo.AuditLog (TicketId, ChangedAt DESC);
GO

/* ============================================================================
   3. ТРИГГЕРЫ АВТОМАТИЧЕСКОГО АУДИТА
   ============================================================================ */

-- 3.1. Логирование создания новой заявки
CREATE TRIGGER dbo.TR_Tickets_AfterInsert
ON dbo.Tickets
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.AuditLog (TicketId, ChangedByEmployeeId, ActionType, OldValue, NewValue, Details)
    SELECT 
        i.TicketId,
        COALESCE(TRY_CAST(SESSION_CONTEXT(N'CurrentUserId') AS INT), i.AuthorId),
        N'Создание заявки',
        NULL,
        i.Status,
        N'Зарегистрирована заявка ' + i.TicketNumber + N' с приоритетом «' + i.Priority + N'»'
    FROM inserted i;
END;
GO

-- 3.2. Логирование смены статуса, приоритета или исполнителя + автообновление дат
CREATE TRIGGER dbo.TR_Tickets_AfterUpdate
ON dbo.Tickets
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF TRIGGER_NESTLEVEL() > 1 RETURN;

    DECLARE @CurrentUserId INT = TRY_CAST(SESSION_CONTEXT(N'CurrentUserId') AS INT);

    UPDATE t
    SET 
        UpdatedAt = SYSDATETIME(),
        ClosedAt = CASE 
            WHEN i.Status IN (N'Решена', N'Закрыта') AND d.Status NOT IN (N'Решена', N'Закрыта') THEN SYSDATETIME()
            WHEN i.Status NOT IN (N'Решена', N'Закрыта') THEN NULL
            ELSE t.ClosedAt
        END
    FROM dbo.Tickets t
    INNER JOIN inserted i ON t.TicketId = i.TicketId
    INNER JOIN deleted d ON t.TicketId = d.TicketId;

    INSERT INTO dbo.AuditLog (TicketId, ChangedByEmployeeId, ActionType, OldValue, NewValue, Details)
    SELECT 
        i.TicketId,
        COALESCE(@CurrentUserId, i.AssigneeId, i.AuthorId),
        N'Смена статуса',
        d.Status,
        i.Status,
        ISNULL(i.ResolutionComment, N'Статус заявки обновлён')
    FROM inserted i
    INNER JOIN deleted d ON i.TicketId = d.TicketId
    WHERE i.Status <> d.Status;

    INSERT INTO dbo.AuditLog (TicketId, ChangedByEmployeeId, ActionType, OldValue, NewValue, Details)
    SELECT 
        i.TicketId,
        COALESCE(@CurrentUserId, i.AssigneeId, i.AuthorId),
        N'Назначение исполнителя',
        ISNULL(empOld.FullName, N'Не назначен'),
        ISNULL(empNew.FullName, N'Не назначен'),
        N'Изменён ответственный инженер'
    FROM inserted i
    INNER JOIN deleted d ON i.TicketId = d.TicketId
    LEFT JOIN dbo.Employees empOld ON d.AssigneeId = empOld.EmployeeId
    LEFT JOIN dbo.Employees empNew ON i.AssigneeId = empNew.EmployeeId
    WHERE ISNULL(i.AssigneeId, -1) <> ISNULL(d.AssigneeId, -1);

    INSERT INTO dbo.AuditLog (TicketId, ChangedByEmployeeId, ActionType, OldValue, NewValue, Details)
    SELECT 
        i.TicketId,
        COALESCE(@CurrentUserId, i.AssigneeId, i.AuthorId),
        N'Изменение приоритета',
        d.Priority,
        i.Priority,
        N'Пересмотрен уровень критичности заявки'
    FROM inserted i
    INNER JOIN deleted d ON i.TicketId = d.TicketId
    WHERE i.Priority <> d.Priority;
END;
GO

/* ============================================================================
   4. ПРЕДСТАВЛЕНИЯ (VIEWS) И ХРАНИМЫЕ ПРОЦЕДУРЫ ДЛЯ WPF-ПРИЛОЖЕНИЯ
   ============================================================================ */

CREATE VIEW dbo.vw_TicketsFull
AS
SELECT 
    t.TicketId,
    t.TicketNumber,
    t.Title,
    t.Description,
    t.Status,
    t.Priority,
    t.CreatedAt,
    t.UpdatedAt,
    t.DeadlineAt,
    t.ClosedAt,
    CAST(CASE 
        WHEN t.Status NOT IN (N'Решена', N'Закрыта') AND t.DeadlineAt < SYSDATETIME() THEN 1 
        ELSE 0 
    END AS BIT) AS IsOverdue,
    t.AuthorId,
    author.FullName      AS AuthorName,
    author.Department    AS AuthorDepartment,
    author.OfficeRoom    AS AuthorRoom,
    t.AssigneeId,
    ISNULL(assignee.FullName, N'Не назначен') AS AssigneeName,
    t.CategoryId,
    cat.CategoryName,
    t.EquipmentId,
    eq.InventoryNumber   AS EquipmentInventoryNumber,
    eq.ModelName         AS EquipmentModelName,
    t.ResolutionComment
FROM dbo.Tickets t
INNER JOIN dbo.Employees author ON t.AuthorId = author.EmployeeId
LEFT JOIN dbo.Employees assignee ON t.AssigneeId = assignee.EmployeeId
INNER JOIN dbo.TicketCategories cat ON t.CategoryId = cat.CategoryId
LEFT JOIN dbo.Equipment eq ON t.EquipmentId = eq.EquipmentId;
GO

CREATE PROCEDURE dbo.sp_GetDashboardStats
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        (SELECT COUNT(*) FROM dbo.Tickets WHERE Status = N'Новая') AS NewTicketsCount,
        (SELECT COUNT(*) FROM dbo.Tickets WHERE Status = N'В работе') AS InProgressTicketsCount,
        (SELECT COUNT(*) FROM dbo.Tickets WHERE Status NOT IN (N'Решена', N'Закрыта') AND DeadlineAt < SYSDATETIME()) AS OverdueSlaCount,
        (SELECT COUNT(*) FROM dbo.Equipment WHERE Status = N'На складе') AS FreeEquipmentCount;
END;
GO

CREATE PROCEDURE dbo.sp_UpdateTicketStatus
    @TicketId          INT,
    @NewStatus         NVARCHAR(25),
    @AssigneeId        INT = NULL,
    @ResolutionComment NVARCHAR(1000) = NULL,
    @CurrentUserId     INT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;

        EXEC sys.sp_set_session_context @key = N'CurrentUserId', @value = @CurrentUserId;

        UPDATE dbo.Tickets
        SET 
            Status = @NewStatus,
            AssigneeId = COALESCE(@AssigneeId, AssigneeId),
            ResolutionComment = COALESCE(@ResolutionComment, ResolutionComment)
        WHERE TicketId = @TicketId;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

/* ============================================================================
   5. ТЕСТОВЫЕ ДАННЫЕ (ОФИС ПАО «РОСТЕЛЕКОМ», С. ПОЧИНКИ)

   ВАЖНО: во всех демонстрационных учётных записях используется один и тот же
   пароль — 12345. В поле PasswordHash хранится его SHA-256 хеш в нижнем регистре:
   5994471abb01112afcc18159f6cc74b4f511b99806da59b3caf5a9c173cacfc5
   ============================================================================ */

INSERT INTO dbo.Roles (RoleName, Description) VALUES
(N'Системный администратор', N'Полный доступ к заявкам, инвентаризации оборудования, справочникам и журналу аудита'),
(N'Руководитель отдела',     N'Просмотр аналитики SLA, назначение исполнителей и контроль загрузки'),
(N'Сотрудник офиса',         N'Создание заявок в техподдержку и отслеживание статуса своих обращений');
GO

INSERT INTO dbo.Employees (FullName, Department, Position, OfficeRoom, PhoneInternal, Email, Login, PasswordHash, RoleId) VALUES
(N'Соколов Артём Сергеевич',     N'Технический отдел',             N'Ведущий системный администратор', N'Каб. 104', N'1041', N'a.sokolov@rtk-local.ru',    N'admin',    N'5994471abb01112afcc18159f6cc74b4f511b99806da59b3caf5a9c173cacfc5', 1),
(N'Морозов Дмитрий Викторович',  N'Технический отдел',             N'Инженер-электроник',              N'Каб. 104', N'1042', N'd.morozov@rtk-local.ru',    N'morozov',  N'5994471abb01112afcc18159f6cc74b4f511b99806da59b3caf5a9c173cacfc5', 1),
(N'Ковалёв Игорь Николаевич',    N'Технический отдел',             N'Начальник технического отдела',   N'Каб. 105', N'1050', N'i.kovalev@rtk-local.ru',    N'kovalev',  N'5994471abb01112afcc18159f6cc74b4f511b99806da59b3caf5a9c173cacfc5', 2),
(N'Смирнова Елена Владимировна', N'Отдел обслуживания клиентов',   N'Старший специалист',              N'Окно №1',  N'2011', N'e.smirnova@rtk-local.ru',   N'smirnova', N'5994471abb01112afcc18159f6cc74b4f511b99806da59b3caf5a9c173cacfc5', 3),
(N'Волкова Наталья Андреевна',   N'Бухгалтерия',                   N'Главный бухгалтер',               N'Каб. 202', N'2021', N'n.volkova@rtk-local.ru',    N'volkova',  N'5994471abb01112afcc18159f6cc74b4f511b99806da59b3caf5a9c173cacfc5', 3),
(N'Лебедев Максим Олегович',     N'Отдел корпоративных продаж',    N'Менеджер по работе с ЮЛ',         N'Каб. 205', N'2053', N'm.lebedev@rtk-local.ru',    N'lebedev',  N'5994471abb01112afcc18159f6cc74b4f511b99806da59b3caf5a9c173cacfc5', 3);
GO

INSERT INTO dbo.Equipment (InventoryNumber, EquipmentType, ModelName, SerialNumber, Status, AssignedToEmployeeId, Location, PurchaseDate, WarrantyUntil, Notes) VALUES
(N'РТК-00101', N'Рабочая станция',     N'HP ProDesk 400 G7 MT',         N'CZC12489KL', N'В работе',  4, N'Зал обслуживания, Окно №1', '2023-05-15', '2026-05-15', N'ОС Astra Linux / Windows 10 Pro'),
(N'РТК-00102', N'МФУ лазерное',        N'Kyocera ECOSYS M2040dn',       N'V8Y9401123', N'В работе',  4, N'Зал обслуживания клиентов', '2022-11-10', '2025-11-10', N'Сетевая печать 192.168.10.45'),
(N'РТК-00103', N'Рабочая станция',     N'Lenovo ThinkCentre M70q',      N'PF39A81M',   N'В работе',  5, N'Каб. 202 (Бухгалтерия)',    '2024-02-20', '2027-02-20', N'Установлена 1С:Предприятие и КриптоПро CSP'),
(N'РТК-00104', N'Коммутатор L2',       N'Eltex MES2324B',               N'ES44001928', N'В работе',  1, N'Серверная (Каб. 104А)',     '2023-08-01', '2028-08-01', N'Магистральный коммутатор офиса'),
(N'РТК-00105', N'Рабочая станция',     N'Dell OptiPlex 3090 SFF',       N'9H4K2P3',    N'На складе', NULL, N'Склад тех. отдела (104)', '2025-01-12', '2028-01-12', N'Резервный ПК, готов к выдаче'),
(N'РТК-00106', N'Монитор 24"',         N'Dell P2422H',                  N'CN08X921',   N'На складе', NULL, N'Склад тех. отдела (104)', '2025-01-12', '2028-01-12', N'В заводской упаковке'),
(N'РТК-00107', N'ИБП',                 N'APC Smart-UPS 1500VA',         N'AS21491088', N'В ремонте', 1, N'Серверная (Каб. 104А)',     '2021-09-14', '2024-09-14', N'Ожидается замена аккумуляторных батарей');
GO

INSERT INTO dbo.TicketCategories (CategoryName, DefaultSlaHours) VALUES
(N'Аппаратные неисправности ПК',         8),
(N'Сеть, VPN и IP-телефония',            4),
(N'Корпоративное ПО и учётные записи',   12),
(N'Оргтехника и печать',                 8),
(N'Выдача и настройка оборудования',     24);
GO

INSERT INTO dbo.Tickets (Title, Description, Status, Priority, CreatedAt, DeadlineAt, ClosedAt, AuthorId, AssigneeId, CategoryId, EquipmentId, ResolutionComment) VALUES
(N'Не печатает сетевое МФУ в клиентском зале', 
 N'При отправке документов на печать из АРМ оператора очередь зависает со статусом «Ошибка печати».', 
 N'Новая', N'Высокий', DATEADD(HOUR, -1, SYSDATETIME()), DATEADD(HOUR, 7, SYSDATETIME()), NULL, 4, NULL, 4, 2, NULL),

(N'Обновление сертификатов КриптоПро и настройка ЭЦП', 
 N'Истекает срок действия квалифицированной электронной подписи главного бухгалтера, требуется переустановка контейнера.', 
 N'В работе', N'Высокий', DATEADD(HOUR, -3, SYSDATETIME()), DATEADD(HOUR, 9, SYSDATETIME()), NULL, 5, 1, 3, 3, NULL),

(N'Периодический обрыв VPN-туннеля до регионального узла', 
 N'Раз в 30–40 минут пропадает доступ к корпоративному порталу и CRM-системе на 2 минуты.', 
 N'В работе', N'Критический', DATEADD(HOUR, -10, SYSDATETIME()), DATEADD(HOUR, -2, SYSDATETIME()), NULL, 6, 2, 2, 4, NULL),

(N'Подготовить рабочее место для нового специалиста продаж', 
 N'Требуется выдать системный блок и монитор со склада, подключить к домену и настроить корпоративную почту.', 
 N'Новая', N'Средний', DATEADD(MINUTE, -35, SYSDATETIME()), DATEADD(HOUR, 23, SYSDATETIME()), NULL, 3, NULL, 5, 5, NULL),

-- Заявка закрыта в срок: ClosedAt раньше DeadlineAt, поэтому попадает в «исполнено вовремя».
(N'Замена термопасты и чистка от пыли системного блока', 
 N'Сильный шум кулера и перегрев процессора при работе в нескольких базах данных.', 
 N'Решена', N'Низкий', DATEADD(DAY, -2, SYSDATETIME()), DATEADD(DAY, -1, SYSDATETIME()), DATEADD(HOUR, -30, SYSDATETIME()), 4, 2, 1, 1, 
 N'Выполнена профилактическая чистка системы охлаждения, температура в норме (42°C).');
GO

EXEC dbo.sp_UpdateTicketStatus 
    @TicketId = 2, 
    @NewStatus = N'В работе', 
    @AssigneeId = 1, 
    @ResolutionComment = N'Принято в работу, запрошен новый контейнер с токена.',
    @CurrentUserId = 1;
GO

/* ============================================================================
   6. ПРОВЕРОЧНЫЕ ЗАПРОСЫ
   ============================================================================ */

SELECT * FROM dbo.vw_TicketsFull ORDER BY CreatedAt DESC;
EXEC dbo.sp_GetDashboardStats;
SELECT * FROM dbo.AuditLog ORDER BY ChangedAt DESC;