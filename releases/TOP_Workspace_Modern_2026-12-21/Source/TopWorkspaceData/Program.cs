using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.EntityFrameworkCore;

namespace TopWorkspace.Data
{
    internal class Program
    {
        private static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            if (args.Contains("--script"))
            {
                await using AppDbContext scriptContext = new AppDbContext();
                string sql = scriptContext.Database.GenerateCreateScript();
                await File.WriteAllTextAsync("create_tables.sql", sql);
                ColorConsole.WriteLine(ConsoleColor.Green, "Скрипт сохранён: create_tables.sql");
                return;
            }

            try
            {
                await using WorkspaceAccessContext workspace = new WorkspaceAccessContext();
                await workspace.InitializeAsync();

                if (args.Contains("--demo"))
                {
                    await RunDemoAsync(workspace);
                    return;
                }

                await RunMenuAsync(workspace);
            }
            catch (ServiceException ex)
            {
                ColorConsole.WriteLine(ConsoleColor.Red, ex.Message);
                Environment.ExitCode = 1;
            }
            catch (Exception ex)
            {
                ColorConsole.WriteLine(ConsoleColor.Red, $"Ошибка работы с базой данных: {ex.Message}");
                Environment.ExitCode = 1;
            }
        }

        private static async Task RunMenuAsync(WorkspaceAccessContext workspace)
        {
            AppDbContext context = workspace.DbContext;
            UserService service = workspace.Users;
            UserSession session = workspace.Session;
            ICurrentUserService currentUser = workspace.CurrentUser;

            while (true)
            {
                Console.WriteLine();

                if (!currentUser.IsAuthenticated)
                {
                    ColorConsole.Write(ConsoleColor.Cyan, "=== TOP Workspace: вход ===");
                    Console.WriteLine("1. Войти");
                    Console.WriteLine("2. Зарегистрироваться (роль «Сотрудник»)");
                    Console.WriteLine("0. Выход");

                    string guestChoice = ReadString("Выберите пункт: ").Trim();

                    try
                    {
                        switch (guestChoice)
                        {
                            case "1":
                                await LoginAsync(session, currentUser);
                                break;
                            case "2":
                                await RegisterAsync(context, service, null);
                                break;
                            case "0":
                                ColorConsole.WriteLine(ConsoleColor.Green, "До свидания!");
                                return;
                            default:
                                ColorConsole.WriteLine(ConsoleColor.Yellow, "Неверный пункт меню.");
                                break;
                        }
                    }
                    catch (ServiceException ex)
                    {
                        ColorConsole.WriteLine(ConsoleColor.Red, ex.Message);
                    }
                    catch (Exception ex)
                    {
                        ColorConsole.WriteLine(ConsoleColor.Red, $"Не удалось выполнить операцию: {ex.Message}");
                    }

                    continue;
                }

                ColorConsole.Write(ConsoleColor.Cyan, "=== TOP Workspace ===");
                ShowSessionInfo(currentUser);

                Console.WriteLine("1. Мой профиль (форма)");
                Console.WriteLine("2. Изменить профиль (форма)");
                Console.WriteLine("3. Сменить пароль");
                Console.WriteLine("4. Загрузить фото");
                Console.WriteLine("5. Показать команды");
                Console.WriteLine("6. Показать пользователей");

                if (currentUser.IsManager || currentUser.IsAdmin)
                {
                    ColorConsole.Write(ConsoleColor.DarkCyan, "--- Управление командами (Руководитель / Администратор) ---");
                    Console.WriteLine("7. Добавить в команду");
                }

                if (currentUser.IsAdmin)
                {
                    ColorConsole.Write(ConsoleColor.DarkCyan, "--- Администрирование (Администратор) ---");
                    Console.WriteLine("8. Зарегистрировать пользователя с выбором ролей");
                    Console.WriteLine("9. Назначить роль пользователю");
                    Console.WriteLine("10. Снять роль у пользователя");
                    Console.WriteLine("11. Заблокировать пользователя");
                    Console.WriteLine("12. Разблокировать пользователя");
                    Console.WriteLine("13. Сбросить пароль пользователю");
                }

                Console.WriteLine("0. Выйти из системы (завершить сеанс)");

                string choice = ReadString("Выберите пункт: ").Trim();

                try
                {
                    switch (choice)
                    {
                        case "1":
                            await ShowProfileFormAsync(context, service, session, false);
                            break;
                        case "2":
                            await ShowProfileFormAsync(context, service, session, true);
                            break;
                        case "3":
                            await ChangePasswordAsync(service, currentUser);
                            break;
                        case "4":
                            await SetPhotoAsync(service, currentUser);
                            break;
                        case "5":
                            await ShowTeamsAsync(context);
                            break;
                        case "6":
                            await ShowUsersAsync(context);
                            break;
                        case "7":
                            currentUser.EnsureAnyRole("Администратор", "Руководитель");
                            await AddToTeamAsync(context, service, currentUser);
                            break;
                        case "8":
                            currentUser.EnsureRole("Администратор");
                            await RegisterAsync(context, service, currentUser);
                            break;
                        case "9":
                            currentUser.EnsureRole("Администратор");
                            await AssignRoleAsync(context, service, currentUser);
                            break;
                        case "10":
                            currentUser.EnsureRole("Администратор");
                            await RevokeRoleAsync(context, service, session, currentUser);
                            break;
                        case "11":
                            currentUser.EnsureRole("Администратор");
                            await BlockAsync(context, service, currentUser);
                            break;
                        case "12":
                            currentUser.EnsureRole("Администратор");
                            await UnblockAsync(context, service, currentUser);
                            break;
                        case "13":
                            currentUser.EnsureRole("Администратор");
                            await AdminResetPasswordAsync(context, service, currentUser);
                            break;
                        case "0":
                            Logout(session, currentUser);
                            break;
                        default:
                            ColorConsole.WriteLine(ConsoleColor.Yellow, "Неверный пункт меню или недостаточно прав.");
                            break;
                    }
                }
                catch (ServiceException ex)
                {
                    ColorConsole.WriteLine(ConsoleColor.Red, ex.Message);
                }
                catch (Exception ex)
                {
                    ColorConsole.WriteLine(ConsoleColor.Red, $"Не удалось выполнить операцию: {ex.Message}");
                }
            }
        }

        private static async Task RunDemoAsync(WorkspaceAccessContext workspace)
        {
            AppDbContext context = workspace.DbContext;
            UserService service = workspace.Users;
            UserSession session = workspace.Session;
            ICurrentUserService currentUser = workspace.CurrentUser;

            await ShowUsersAsync(context);

            try
            {
                await session.LoginAsync("ivanov", "wrong");
            }
            catch (ServiceException ex)
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, $"Ожидаемая ошибка входа: {ex.Message}");
            }

            User logged = await session.LoginAsync("ivanov", "Pass123");
            ColorConsole.WriteLine(ConsoleColor.Green, $"\nВход выполнен: {logged.FullName}");
            Console.WriteLine($"ICurrentUserService -> ID: {currentUser.UserId}, Роли: {string.Join(", ", currentUser.Roles)}");

            User petrova = await context.Users.AsNoTracking().SingleAsync(u => u.Login == "petrova");
            try
            {
                await service.BlockAsync(currentUser.GetRequiredUserId(), petrova.UserId);
            }
            catch (ServiceException ex)
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, $"Ожидаемая ошибка доступа: {ex.Message}");
            }

            session.Logout();

            await session.LoginAsync("admin", "Pass123");
            await service.BlockAsync(currentUser.GetRequiredUserId(), logged.UserId);
            session.Logout();

            try
            {
                await session.LoginAsync("ivanov", "Pass123");
            }
            catch (ServiceException ex)
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, $"Ожидаемая ошибка входа: {ex.Message}");
            }
            User admin = await session.LoginAsync("admin", "Pass123");
            await service.UnblockAsync(currentUser.GetRequiredUserId(), logged.UserId);
            ColorConsole.WriteLine(ConsoleColor.Green, "Пользователь ivanov разблокирован.");
            await service.ResetPasswordByAdminAsync(currentUser.GetRequiredUserId(), petrova.UserId, "TempPass789");
            ColorConsole.WriteLine(ConsoleColor.Green, "Администратор сбросил пароль пользователю petrova.");
            await service.ResetPasswordByAdminAsync(currentUser.GetRequiredUserId(), petrova.UserId, "Pass123");
            try
            {
                await service.BlockAsync(currentUser.GetRequiredUserId(), admin.UserId);
            }
            catch (ServiceException ex)
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, $"Ожидаемая ошибка: {ex.Message}");
            }
            await service.UpdateProfileAsync(
            currentUser.GetRequiredUserId(),
            petrova.UserId,
            petrova.FullName,
            petrova.Email,
            "+7 900 000-00-03",
            petrova.DepartmentId,
            petrova.PositionId);
            byte[] photo = { 0x89, 0x50, 0x4E, 0x47 };
            await service.SetPhotoAsync(currentUser.GetRequiredUserId(), petrova.UserId, photo, "image/png");
            UserPhoto? savedPhoto = await service.GetPhotoAsync(petrova.UserId);
            ColorConsole.WriteLine(ConsoleColor.Green, $"Фото petrova сохранено: {savedPhoto?.Data.Length ?? 0} байт ({savedPhoto?.ContentType}).");
            await ShowTeamsAsync(context);
        }
        private static void ShowSessionInfo(ICurrentUserService currentUser)
        {
            if (!currentUser.IsAuthenticated)
            {
                return;
            }
            string roles = string.Join(", ", currentUser.Roles);
            Console.WriteLine($"Вы вошли как: {currentUser.FullName} (ID {currentUser.UserId}, роли: {roles})");
        }
        private static async Task LoginAsync(UserSession session, ICurrentUserService currentUser)
        {
            LoginForm form = LoginForm.CreateEmpty();
            User? user = await form.OpenAsync(session);
            if (user != null)
            {
                ColorConsole.WriteLine(ConsoleColor.Green, $"Вход выполнен: {currentUser.FullName} (ID {currentUser.UserId})");
            }
        }
        private static void Logout(UserSession session, ICurrentUserService currentUser)
        {
            string fullName = currentUser.FullName.Length > 0 ? currentUser.FullName : "пользователь";
            session.Logout();
            Console.WriteLine();
            ColorConsole.WriteLine(ConsoleColor.Green, $"Сеанс пользователя «{fullName}» завершён.");
            ColorConsole.WriteLine(ConsoleColor.Cyan, "Возврат к экрану входа.");
        }
        private static async Task RegisterAsync(AppDbContext context, UserService service, ICurrentUserService? currentUser)
        {
            ColorConsole.WriteLine(ConsoleColor.Cyan, "Регистрация пользователя");
            var departments = await context.Departments.AsNoTracking().OrderBy(d => d.DepartmentId).ToListAsync();
            var positions = await context.Positions.AsNoTracking().OrderBy(p => p.PositionId).ToListAsync();
            if (currentUser == null)
            {
                Console.WriteLine("Новому пользователю будет назначена роль «Сотрудник».");
            }
            else
            {
                var roles = await context.Roles.AsNoTracking().OrderBy(r => r.RoleId).Select(r => r.Name).ToListAsync();
                Console.WriteLine($"Роли: {string.Join(", ", roles)}");
            }
            Console.WriteLine($"Подразделения: {string.Join(", ", departments.Select(d => $"{d.DepartmentId} — {d.Name}"))}");
            Console.WriteLine($"Должности: {string.Join(", ", positions.Select(p => $"{p.PositionId} — {p.Name}"))}");
            string password = LoginForm.ReadPassword("Пароль (не менее 6 символов): ");
            string confirmation = LoginForm.ReadPassword("Повторите пароль: ");
            if (!string.Equals(password, confirmation, StringComparison.Ordinal))
            {
                throw new ServiceException("Пароль и подтверждение не совпадают.");
            }
            RegisterUserRequest request = new RegisterUserRequest
            {
                Login = ReadString("Логин: "),
                Password = password,
                FullName = ReadString("ФИО: "),
                Email = ReadString("Email: "),
                Phone = ReadString("Телефон (можно пусто): "),
                DepartmentId = ReadOptionalInt("ID подразделения (можно пусто): "),
                PositionId = ReadOptionalInt("ID должности (можно пусто): "),
                Roles = new[] { "Сотрудник" }
            };
            if (currentUser != null)
            {
                request.Roles = ReadString("Роли через запятую: ")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }
            int? actorId = currentUser?.UserId;
            try
            {
                User user = await service.RegisterAsync(actorId, request);
                string roleList = string.Join(", ", user.UserRoles.Select(ur => ur.Role?.Name ?? string.Empty));
                ColorConsole.WriteLine(ConsoleColor.Green,
                $"Учётная запись «{user.Login}» создана и активирована (ID {user.UserId}, роль: {roleList}).");
            }
            finally
            {
                request.Password = string.Empty;
                password = string.Empty;
                confirmation = string.Empty;
            }
        }
        private static async Task ShowProfileFormAsync(AppDbContext context, UserService service, UserSession session, bool editMode)
        {
            TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Thread thread = new(() =>
            {
                try
                {
                    using ProfileForm form = new(context, service, session, editMode);
                    Application.Run(form);
                }
                catch (Exception ex)
                {
                    ColorConsole.WriteLine(ConsoleColor.Red, $"Ошибка формы профиля: {ex.Message}");
                }
                finally
                {
                    completion.TrySetResult(true);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            await completion.Task;
        }
        private static async Task ChangePasswordAsync(UserService service, ICurrentUserService currentUser)
        {
            string currentPassword = LoginForm.ReadPassword("Текущий пароль: ");
            string newPassword = LoginForm.ReadPassword("Новый пароль: ");
            string confirmPassword = LoginForm.ReadPassword("Повторите новый пароль: ");
            if (newPassword != confirmPassword)
            {
                throw new ServiceException("Новый пароль и подтверждение не совпадают.");
            }
            await service.ChangePasswordAsync(currentUser.GetRequiredUserId(), currentPassword, newPassword);
            ColorConsole.WriteLine(ConsoleColor.Green, "Пароль изменён.");
        }
        private static async Task AdminResetPasswordAsync(AppDbContext context, UserService service, ICurrentUserService currentUser)
        {
            await ShowUsersAsync(context);
            int userId = ReadRequiredInt("ID пользователя для сброса пароля: ");
            string newPassword = LoginForm.ReadPassword("Новый пароль (минимум 6 символов): ");
            string confirmPassword = LoginForm.ReadPassword("Повторите новый пароль: ");
            if (newPassword != confirmPassword)
            {
                throw new ServiceException("Новый пароль и подтверждение не совпадают.");
            }
            await service.ResetPasswordByAdminAsync(currentUser.GetRequiredUserId(), userId, newPassword);
            ColorConsole.WriteLine(ConsoleColor.Green, "Пароль пользователя успешно сброшен администратором.");
        }
        private static async Task SetPhotoAsync(UserService service, ICurrentUserService currentUser)
        {
            int userId = currentUser.GetRequiredUserId();
            string path = ReadString("Путь к файлу (JPEG или PNG): ").Trim().Trim('"');
            if (!File.Exists(path))
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Файл не найден.");
                return;
            }
            string extension = Path.GetExtension(path).ToLowerInvariant();
            string contentType;
            if (extension == ".jpg" || extension == ".jpeg")
            {
                contentType = "image/jpeg";
            }
            else if (extension == ".png")
            {
                contentType = "image/png";
            }
            else
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Допустимые форматы фото: JPEG и PNG.");
                return;
            }
            byte[] data = await File.ReadAllBytesAsync(path);
            await service.SetPhotoAsync(userId, userId, data, contentType);
            ColorConsole.WriteLine(ConsoleColor.Green, $"Фото загружено: {data.Length} байт.");
        }
        private static async Task AssignRoleAsync(AppDbContext context, UserService service, ICurrentUserService currentUser)
        {
            await ShowUsersAsync(context);
            var roles = await context.Roles.AsNoTracking().OrderBy(r => r.RoleId).Select(r => r.Name).ToListAsync();
            Console.WriteLine($"Роли: {string.Join(", ", roles)}");
            int userId = ReadRequiredInt("ID пользователя: ");
            string roleName = ReadString("Название роли: ").Trim();
            await service.AssignRoleAsync(currentUser.GetRequiredUserId(), userId, roleName);
            ColorConsole.WriteLine(ConsoleColor.Green, "Роль назначена.");
        }
        private static async Task RevokeRoleAsync(AppDbContext context, UserService service, UserSession session, ICurrentUserService currentUser)
        {
            await ShowUsersAsync(context);
            int userId = ReadRequiredInt("ID пользователя: ");
            string roleName = ReadString("Название снимаемой роли: ").Trim();
            await service.RevokeRoleAsync(currentUser.GetRequiredUserId(), userId, roleName);
            if (userId == currentUser.UserId)
            {
                await session.RefreshAsync();
            }
            ColorConsole.WriteLine(ConsoleColor.Green, "Роль снята.");
        }
        private static async Task AddToTeamAsync(AppDbContext context, UserService service, ICurrentUserService currentUser)
        {
            await ShowTeamsAsync(context);
            await ShowUsersAsync(context);
            int teamId = ReadRequiredInt("ID команды: ");
            int userId = ReadRequiredInt("ID пользователя: ");
            string teamRole = ReadString("Роль в команде (можно пусто): ").Trim();
            await service.AddToTeamAsync(currentUser.GetRequiredUserId(), teamId, userId, teamRole.Length == 0 ? null : teamRole);
            ColorConsole.WriteLine(ConsoleColor.Green, "Пользователь добавлен в команду.");
        }
        private static async Task BlockAsync(AppDbContext context, UserService service, ICurrentUserService currentUser)
        {
            await ShowUsersAsync(context);
            int userId = ReadRequiredInt("ID пользователя для блокировки: ");
            await service.BlockAsync(currentUser.GetRequiredUserId(), userId);
            ColorConsole.WriteLine(ConsoleColor.Green, "Пользователь заблокирован.");
        }
        private static async Task UnblockAsync(AppDbContext context, UserService service, ICurrentUserService currentUser)
        {
            await ShowUsersAsync(context);
            int userId = ReadRequiredInt("ID пользователя для разблокировки: ");
            await service.UnblockAsync(currentUser.GetRequiredUserId(), userId);
            ColorConsole.WriteLine(ConsoleColor.Green, "Пользователь разблокирован.");
        }
        private static async Task ShowUsersAsync(AppDbContext context)
        {
            var users = await context.Users
            .AsNoTracking()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.Department)
            .Include(u => u.Position)
            .Include(u => u.TeamMembers).ThenInclude(tm => tm.Team)
            .OrderBy(u => u.UserId)
            .ToListAsync();
            Console.WriteLine();
            ColorConsole.Write(ConsoleColor.Cyan, "Пользователи:");
            foreach (User user in users)
            {
                string roles = string.Join(", ", user.UserRoles.Select(ur => ur.Role?.Name ?? string.Empty));
                string teams = string.Join(", ", user.TeamMembers.Select(tm => tm.Team?.Name ?? string.Empty));
                string status = user.Status == AccountStatus.Active ? "активна" : "заблокирована";
                Console.WriteLine(
                $"#{user.UserId} {user.Login,-8} | {user.FullName,-24} | {status,-13} | " +
                $"{user.Position?.Name ?? "—",-22} | {user.Department?.Name ?? "—",-14} | " +
                $"роли: {roles} | команды: {teams}");
            }
        }
        private static async Task ShowTeamsAsync(AppDbContext context)
        {
            var teams = await context.Teams
            .AsNoTracking()
            .Include(t => t.Members).ThenInclude(m => m.User)
            .OrderBy(t => t.TeamId)
            .ToListAsync();
            Console.WriteLine();
            ColorConsole.Write(ConsoleColor.Cyan, "Команды:");
            foreach (Team team in teams)
            {
                string members = string.Join(", ", team.Members.Select(m =>
                $"{m.User?.FullName ?? "—"} ({m.TeamRole ?? "участник"})"));
                Console.WriteLine($"#{team.TeamId} {team.Name} | {team.Description ?? "—"} | участники: {members}");
            }
        }
        private static string ReadString(string prompt)
        {
            Console.Write(prompt);
            string? value = Console.ReadLine();
            if (value == null)
            {
                throw new ServiceException("Ввод завершён.");
            }
            return value;
        }
        private static int ReadRequiredInt(string prompt)
        {
            while (true)
            {
                string value = ReadString(prompt).Trim();
                if (int.TryParse(value, out int result))
                {
                    return result;
                }
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Введите целое число.");
            }
        }
        private static int? ReadOptionalInt(string prompt)
        {
            while (true)
            {
                string value = ReadString(prompt).Trim();
                if (value.Length == 0)
                {
                    return null;
                }
                if (int.TryParse(value, out int result))
                {
                    return result;
                }
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Введите целое число или оставьте строку пустой.");
            }
        }
    }
}