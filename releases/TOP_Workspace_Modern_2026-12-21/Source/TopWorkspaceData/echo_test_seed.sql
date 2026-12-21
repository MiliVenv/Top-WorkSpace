-- SQLite seed for the schema in create_tables.sql.
-- Demo only: all accounts use the password EchoTest!2026; change/remove before any real deployment.
-- Hash parameters match PasswordHasher.cs: PBKDF2-HMAC-SHA512, 100000 iterations, 64-byte hash, 16-byte random salt.
PRAGMA foreign_keys = ON;
BEGIN TRANSACTION;

INSERT INTO Roles (Name, Description) SELECT 'Администратор', 'Полный доступ к системе' WHERE NOT EXISTS (SELECT 1 FROM Roles WHERE Name = 'Администратор');
INSERT INTO Roles (Name, Description) SELECT 'Руководитель', 'Управление командой и проектами' WHERE NOT EXISTS (SELECT 1 FROM Roles WHERE Name = 'Руководитель');
INSERT INTO Roles (Name, Description) SELECT 'Сотрудник', 'Работа с назначенными задачами' WHERE NOT EXISTS (SELECT 1 FROM Roles WHERE Name = 'Сотрудник');

INSERT INTO Users (Login, PasswordHash, PasswordSalt, FullName, Status, Email) SELECT 'echo_admin', X'52809293A336BA7C797E9E75650D7E1BBC93D72E534FD225FD0D49797D7507A04823D04DE5CCAA33C47EF999F41A33353B8125722D24DA998EBC45A38B34EDE5', X'B1173DF2D37D2607A9041B5E4B1BF289', 'Тестовый Администратор', 1, 'echo.admin@example.test' WHERE NOT EXISTS (SELECT 1 FROM Users WHERE Login = 'echo_admin');
INSERT INTO Users (Login, PasswordHash, PasswordSalt, FullName, Status, Email) SELECT 'echo_lead', X'7E40F68620F11CA5AB1660E3F22F3D13F00CA55772FE03100E2EE32A023C3CA3A8E25C3C4E2822CCA88AC176DD7AF7724EB8F7F0E40795AA9855BBD5625F508F', X'F8A1AD74E02D8427F6A578C037208118', 'Тестовый Руководитель', 1, 'echo.lead@example.test' WHERE NOT EXISTS (SELECT 1 FROM Users WHERE Login = 'echo_lead');
INSERT INTO Users (Login, PasswordHash, PasswordSalt, FullName, Status, Email) SELECT 'echo_user', X'DCDDF317CED6C000496492FCB9BAB9E4263CE3022A5C3B3293DEC5B506AD8E096DED9F4248F71AB67B4FCE455F63C8D62D29C3C410D363FECDCF2C2D4A3050F4', X'6E2A6FEF1918E0D9E165A639469A3C49', 'Тестовый Пользователь', 1, 'echo.user@example.test' WHERE NOT EXISTS (SELECT 1 FROM Users WHERE Login = 'echo_user');
INSERT INTO Users (Login, PasswordHash, PasswordSalt, FullName, Status, Email) SELECT 'echo_blocked', X'2F2B451726015E6F6E5A87683EDC4E03350FC190E3A848FD1149CA0D6616F5615D71E9B0DDD3F16A89B276540898BC5856D30AB2F15479CEA0228F5738568C12', X'BBCD20731CA9A4818F1552C9E576C675', 'Заблокированный Пользователь', 2, 'echo.blocked@example.test' WHERE NOT EXISTS (SELECT 1 FROM Users WHERE Login = 'echo_blocked');

INSERT INTO UserRoles (UserId, RoleId) SELECT u.UserId, r.RoleId FROM Users u JOIN Roles r ON r.Name = 'Администратор' WHERE u.Login = 'echo_admin' AND NOT EXISTS (SELECT 1 FROM UserRoles ur WHERE ur.UserId = u.UserId AND ur.RoleId = r.RoleId);
INSERT INTO UserRoles (UserId, RoleId) SELECT u.UserId, r.RoleId FROM Users u JOIN Roles r ON r.Name = 'Руководитель' WHERE u.Login = 'echo_lead' AND NOT EXISTS (SELECT 1 FROM UserRoles ur WHERE ur.UserId = u.UserId AND ur.RoleId = r.RoleId);
INSERT INTO UserRoles (UserId, RoleId) SELECT u.UserId, r.RoleId FROM Users u JOIN Roles r ON r.Name = 'Сотрудник' WHERE u.Login = 'echo_user' AND NOT EXISTS (SELECT 1 FROM UserRoles ur WHERE ur.UserId = u.UserId AND ur.RoleId = r.RoleId);
INSERT INTO UserRoles (UserId, RoleId) SELECT u.UserId, r.RoleId FROM Users u JOIN Roles r ON r.Name = 'Сотрудник' WHERE u.Login = 'echo_blocked' AND NOT EXISTS (SELECT 1 FROM UserRoles ur WHERE ur.UserId = u.UserId AND ur.RoleId = r.RoleId);

COMMIT;
