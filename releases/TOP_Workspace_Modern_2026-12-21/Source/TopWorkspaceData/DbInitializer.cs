using Microsoft.EntityFrameworkCore;

namespace TopWorkspace.Data
{
    // Первичное создание базы и заполнение её тестовыми данными
    public static class DbInitializer
    {
        public static async Task InitializeAsync(AppDbContext context)
        {
            // Создаём файл базы и таблицы, если их ещё нет
            await context.Database.EnsureCreatedAsync();

            // Справочники заполняем только при первом запуске
            if (!await context.Roles.AnyAsync())
            {
                context.Roles.AddRange(
                    new Role[]
                    {
                        new Role { Name = "Администратор", Description = "Полный доступ к системе" },
                        new Role { Name = "Руководитель", Description = "Управление командой и проектами" },
                        new Role { Name = "Сотрудник", Description = "Работа с назначенными задачами" }
                    });
            }

            if (!await context.Departments.AnyAsync())
            {
                context.Departments.AddRange(
                    new Department[]
                    {
                        new Department { Name = "ИТ-отдел", Description = "Разработка и поддержка ПО" },
                        new Department { Name = "Отдел качества", Description = "Тестирование" }
                    });
            }

            if (!await context.Positions.AnyAsync())
            {
                context.Positions.AddRange(
                    new Position[]
                    {
                        new Position { Name = "Администратор системы" },
                        new Position { Name = "Руководитель проекта" },
                        new Position { Name = "Разработчик" },
                        new Position { Name = "Тестировщик" }
                    });
            }

            if (!await context.Teams.AnyAsync())
            {
                context.Teams.AddRange(
                    new Team[]
                    {
                        new Team { Name = "Команда 1", Description = "Разработка модуля пользователей" },
                        new Team { Name = "Команда 2", Description = "Разработка модуля задач" }
                    });
            }

            // Справочник прав доступа создаём один раз
            if (!await context.Permissions.AnyAsync())
            {
                context.Permissions.AddRange(
                    new Permission[]
                    {
                        new Permission { Code = "Users.Read", Description = "Просмотр списка всех пользователей" },
                        new Permission { Code = "Users.ReadSelf", Description = "Просмотр собственного профиля" },
                        new Permission { Code = "Users.Create", Description = "Регистрация пользователей с любыми ролями" },
                        new Permission { Code = "Users.Block", Description = "Блокировка и разблокировка пользователей" },
                        new Permission { Code = "Roles.Assign", Description = "Назначение и отзыв ролей" },
                        new Permission { Code = "Passwords.Reset", Description = "Сброс паролей пользователей" },
                        new Permission { Code = "Teams.Manage", Description = "Управление составом команд" },
                        new Permission { Code = "Tasks.Manage", Description = "Создание и редактирование задач" },
                        new Permission { Code = "Tasks.Assign", Description = "Назначение исполнителей задач" },
                        new Permission { Code = "Tasks.ViewAssigned", Description = "Просмотр назначенных задач" },
                        new Permission { Code = "Tasks.UpdateStatus", Description = "Изменение статуса своих задач" }
                    });
            }

            // Сохраняем справочники, чтобы EF присвоил им ID
            await context.SaveChangesAsync();

            // Распределяем права между ролями (многие ко многим)
            if (!await context.RolePermissions.AnyAsync())
            {
                Dictionary<string, string[]> rolePermissions = new()
                {
                    ["Администратор"] = new[]
                    {
                        "Users.Read", "Users.ReadSelf", "Users.Create", "Users.Block",
                        "Roles.Assign", "Passwords.Reset", "Teams.Manage", "Tasks.Manage", "Tasks.Assign"
                    },
                    ["Руководитель"] = new[]
                    {
                        "Users.Read", "Users.ReadSelf", "Teams.Manage", "Tasks.Manage", "Tasks.Assign"
                    },
                    ["Сотрудник"] = new[]
                    {
                        "Users.ReadSelf", "Tasks.ViewAssigned", "Tasks.UpdateStatus"
                    }
                };

                foreach (KeyValuePair<string, string[]> pair in rolePermissions)
                {
                    Role? role = await context.Roles.FirstOrDefaultAsync(r => r.Name == pair.Key);
                    if (role == null)
                    {
                        continue;
                    }

                    foreach (string code in pair.Value)
                    {
                        Permission? permission = await context.Permissions.FirstOrDefaultAsync(p => p.Code == code);
                        if (permission != null)
                        {
                            context.RolePermissions.Add(new RolePermission
                            {
                                RoleId = role.RoleId,
                                PermissionId = permission.PermissionId
                            });
                        }
                    }
                }

                await context.SaveChangesAsync();
            }

            // Тестовых пользователей создаём один раз
            if (await context.Users.AnyAsync())
            {
                return;
            }

            // Помощники для получения ID подразделения и должности по названию
            int Dep(string name)
            {
                return context.Departments.Single(d => d.Name == name).DepartmentId;
            }

            int Pos(string name)
            {
                return context.Positions.Single(p => p.Name == name).PositionId;
            }

            // Пользователи создаются через сервис, чтобы пароли сразу хешировались
            UserService users = new UserService(context);

            User admin = await users.RegisterBySystemAsync(new RegisterUserRequest
            {
                Login = "admin",
                Password = "Pass123",
                FullName = "Администратор Системы",
                Email = "admin@top.local",
                Roles = new[] { "Администратор" },
                Phone = "+7 900 000-00-01",
                DepartmentId = Dep("ИТ-отдел"),
                PositionId = Pos("Администратор системы")
            });

            User ivanov = await users.RegisterBySystemAsync(new RegisterUserRequest
            {
                Login = "ivanov",
                Password = "Pass123",
                FullName = "Иванов Иван Иванович",
                Email = "ivanov@top.local",
                Roles = new[] { "Руководитель", "Сотрудник" },
                Phone = "+7 900 000-00-02",
                DepartmentId = Dep("ИТ-отдел"),
                PositionId = Pos("Руководитель проекта")
            });

            User petrova = await users.RegisterBySystemAsync(new RegisterUserRequest
            {
                Login = "petrova",
                Password = "Pass123",
                FullName = "Петрова Анна Сергеевна",
                Email = "petrova@top.local",
                Roles = new[] { "Сотрудник" },
                DepartmentId = Dep("ИТ-отдел"),
                PositionId = Pos("Разработчик")
            });

            User sidorov = await users.RegisterBySystemAsync(new RegisterUserRequest
            {
                Login = "sidorov",
                Password = "Pass123",
                FullName = "Сидоров Пётр Алексеевич",
                Email = "sidorov@top.local",
                Roles = new[] { "Сотрудник" },
                DepartmentId = Dep("Отдел качества"),
                PositionId = Pos("Тестировщик")
            });

            // Распределяем пользователей по командам
            Team team1 = await context.Teams.FirstAsync(t => t.Name == "Команда 1");
            Team team2 = await context.Teams.FirstAsync(t => t.Name == "Команда 2");

            await users.AddToTeamAsync(admin.UserId, team1.TeamId, ivanov.UserId, "Руководитель");
            await users.AddToTeamAsync(admin.UserId, team1.TeamId, petrova.UserId, "Участник");
            await users.AddToTeamAsync(admin.UserId, team2.TeamId, sidorov.UserId, "Участник");
        }
    }
}
