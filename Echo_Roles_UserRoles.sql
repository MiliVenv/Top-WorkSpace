/*
  TOP Workspace / Echo
  Модуль ролей и связей пользователей с ролями
  SQL Server

  Предположение для интеграции:
  dbo.Users уже создан командой Echo и содержит UserId INT.
  Если тип UserId в общей таблице Users другой, тип UserRoles.UserId
  необходимо привести к нему до запуска скрипта.

  Скрипт создаёт:
    1) dbo.Roles
    2) dbo.UserRoles
    3) три базовые роли: Администратор, Руководитель, Пользователь

  Скрипт можно запускать повторно: существующие таблицы и роли не дублируются.
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
    BEGIN
        THROW 50001, N'Не найдена таблица dbo.Users. Сначала согласуйте и создайте таблицу пользователей с полем UserId INT.', 1;
    END;

    IF COL_LENGTH(N'dbo.Users', N'UserId') IS NULL
    BEGIN
        THROW 50002, N'В таблице dbo.Users отсутствует поле UserId.', 1;
    END;

    IF NOT EXISTS (
        SELECT 1
        FROM sys.columns c
        JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'dbo.Users')
          AND c.name = N'UserId'
          AND t.name = N'int'
    )
    BEGIN
        THROW 50003, N'Ожидается dbo.Users.UserId типа INT. Согласуйте тип идентификатора с участником, отвечающим за таблицу Users.', 1;
    END;

    IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.Roles
        (
            RoleId       INT IDENTITY(1,1) NOT NULL,
            RoleCode     NVARCHAR(30) NOT NULL,
            RoleName     NVARCHAR(100) NOT NULL,
            Description  NVARCHAR(500) NULL,
            IsSystem     BIT NOT NULL
                CONSTRAINT DF_Roles_IsSystem DEFAULT (1),
            CreatedAt    DATETIME2(0) NOT NULL
                CONSTRAINT DF_Roles_CreatedAt DEFAULT (SYSDATETIME()),

            CONSTRAINT PK_Roles PRIMARY KEY (RoleId),
            CONSTRAINT UQ_Roles_RoleCode UNIQUE (RoleCode),
            CONSTRAINT UQ_Roles_RoleName UNIQUE (RoleName)
        );
    END;

    IF OBJECT_ID(N'dbo.UserRoles', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.UserRoles
        (
            UserId      INT NOT NULL,
            RoleId      INT NOT NULL,
            AssignedAt  DATETIME2(0) NOT NULL
                CONSTRAINT DF_UserRoles_AssignedAt DEFAULT (SYSDATETIME()),

            CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId),
            CONSTRAINT FK_UserRoles_Users
                FOREIGN KEY (UserId) REFERENCES dbo.Users(UserId),
            CONSTRAINT FK_UserRoles_Roles
                FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId)
        );

        CREATE INDEX IX_UserRoles_RoleId
            ON dbo.UserRoles(RoleId);
    END;

    -- Базовые роли. RoleCode используется как устойчивый код для интеграции.
    IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleCode = N'ADMIN')
        INSERT INTO dbo.Roles (RoleCode, RoleName, Description)
        VALUES (N'ADMIN', N'Администратор',
                N'Управление пользователями и настройками системы.');

    IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleCode = N'MANAGER')
        INSERT INTO dbo.Roles (RoleCode, RoleName, Description)
        VALUES (N'MANAGER', N'Руководитель',
                N'Управление работой команды и контроль задач в пределах предоставленных прав.');

    IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleCode = N'USER')
        INSERT INTO dbo.Roles (RoleCode, RoleName, Description)
        VALUES (N'USER', N'Пользователь',
                N'Работа с доступными пользователю функциями системы.');

    COMMIT TRANSACTION;

    PRINT N'Структура Roles и UserRoles создана или уже существует.';
    PRINT N'Базовые роли проверены.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
