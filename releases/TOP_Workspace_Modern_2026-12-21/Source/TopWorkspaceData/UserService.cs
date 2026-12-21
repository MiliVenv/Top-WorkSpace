using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace TopWorkspace.Data
{
    // Ошибка бизнес-логики: её текст можно показывать пользователю
    public class ServiceException : Exception
    {
        public ServiceException(string message)
            : base(message)
        {
        }
    }

    // Данные, которые приходят из формы регистрации
    public class RegisterUserRequest
    {
        public string Login { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string[] Roles { get; set; } = Array.Empty<string>();
        public string? Phone { get; set; }
        public int? DepartmentId { get; set; }
        public int? PositionId { get; set; }
    }

    // Основная бизнес-логика: регистрация, вход, пароль, профиль, блокировка, роли и команды
    public class UserService
    {
        public const int MaxPhotoBytes = 2 * 1024 * 1024;

        private static readonly string[] AllowedPhotoTypes = { "image/jpeg", "image/png" };
        private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
        private static readonly Regex PhoneRegex = new(@"^\+?[0-9\s\-\(\)]{7,20}$", RegexOptions.Compiled);

        private readonly AppDbContext context;

        public UserService(AppDbContext context)
        {
            this.context = context;
        }

        // Телефон: допустимые символы, не длиннее 20 знаков и хотя бы одна цифра
        private static bool IsValidPhone(string phone)
        {
            return phone.Length <= 20
                && PhoneRegex.IsMatch(phone)
                && phone.Any(char.IsDigit);
        }

        // Служебная регистрация при первом запуске (тестовые пользователи с разными ролями)
        internal Task<User> RegisterBySystemAsync(RegisterUserRequest request)
        {
            return RegisterCoreAsync(request, request.Roles);
        }

        // Обычная регистрация: без входа доступна только роль «Сотрудник»,
        // остальные роли может назначать только администратор
        public async Task<User> RegisterAsync(int? actorId, RegisterUserRequest request)
        {
            string[] roleNames;
            if (actorId == null)
            {
                roleNames = new[] { "Сотрудник" };
            }
            else
            {
                await EnsureAnyRoleAsync(actorId.Value, "Администратор");
                roleNames = request.Roles;
            }

            return await RegisterCoreAsync(request, roleNames);
        }

        private async Task<User> RegisterCoreAsync(RegisterUserRequest request, string[] roleNames)
        {
            // Убираем лишние пробелы и проверяем обязательные поля
            string login = (request.Login ?? string.Empty).Trim();
            string fullName = (request.FullName ?? string.Empty).Trim();
            string email = (request.Email ?? string.Empty).Trim();
            string? phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

            if (login.Length < 3 || login.Length > 50)
            {
                throw new ServiceException("Логин должен содержать от 3 до 50 символов.");
            }
            if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 6)
            {
                throw new ServiceException("Пароль должен содержать минимум 6 символов.");
            }
            if (fullName.Length == 0 || fullName.Length > 150)
            {
                throw new ServiceException("Укажите ФИО (не более 150 символов).");
            }
            if (!EmailRegex.IsMatch(email) || email.Length > 150)
            {
                throw new ServiceException("Некорректный email.");
            }
            if (phone != null && !IsValidPhone(phone))
            {
                throw new ServiceException("Некорректный номер телефона.");
            }
            string[] uniqueRoles = (roleNames ?? Array.Empty<string>())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim())
                .Distinct()
                .ToArray();
            if (uniqueRoles.Length == 0)
            {
                throw new ServiceException("У пользователя должна быть хотя бы одна роль.");
            }

            // Логин и email должны быть уникальными
            if (await context.Users.AnyAsync(u => u.Login == login))
            {
                throw new ServiceException($"Логин «{login}» уже занят.");
            }
            if (await context.Users.AnyAsync(u => u.Email == email))
            {
                throw new ServiceException($"Email «{email}» уже используется.");
            }

            // Проверяем, что выбранные подразделение и должность существуют
            if (request.DepartmentId != null && !await context.Departments.AnyAsync(d => d.DepartmentId == request.DepartmentId))
            {
                throw new ServiceException("Подразделение не найдено.");
            }
            if (request.PositionId != null && !await context.Positions.AnyAsync(p => p.PositionId == request.PositionId))
            {
                throw new ServiceException("Должность не найдена.");
            }

            // Пароль сразу превращаем в хеш с солью
            (byte[] hash, byte[] salt) = PasswordHasher.Hash(request.Password);
            User user = new User
            {
                Login = login,
                PasswordHash = hash,
                PasswordSalt = salt,
                FullName = fullName,
                Email = email,
                Phone = phone,
                Status = AccountStatus.Active,
                DepartmentId = request.DepartmentId,
                PositionId = request.PositionId
            };

            // Назначаем роли по их названиям
            foreach (string roleName in uniqueRoles)
            {
                Role role = await context.Roles.FirstOrDefaultAsync(x => x.Name == roleName)
                    ?? throw new ServiceException($"Роль «{roleName}» не найдена.");
                user.UserRoles.Add(new UserRole { Role = role });
            }

            context.Users.Add(user);
            await context.SaveChangesAsync();
            return user;
        }

        public async Task<User> AuthenticateAsync(string login, string password)
        {
            // Загружаем пользователя вместе с ролями и профилем
            string normalizedLogin = (login ?? string.Empty).Trim();
            User? user = await context.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Include(u => u.Department)
                .Include(u => u.Position)
                .Include(u => u.TeamMembers).ThenInclude(tm => tm.Team)
                .FirstOrDefaultAsync(u => u.Login == normalizedLogin);

            // Один и тот же текст ошибки, чтобы не раскрывать, существует ли логин
            if (user == null || !PasswordHasher.Verify(password ?? string.Empty, user.PasswordHash, user.PasswordSalt))
            {
                throw new ServiceException("Неверный логин или пароль.");
            }
            if (user.Status != AccountStatus.Active)
            {
                string statusMessage = user.Status == AccountStatus.Blocked
                    ? "Учётная запись заблокирована."
                    : "Учётная запись не активна.";
                throw new ServiceException(statusMessage);
            }

            return user;
        }

        public async Task<User?> GetUserAsync(int userId)
        {
            // Используется для показа профиля и обновления данных сессии
            return await context.Users
                .AsNoTracking()
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Include(u => u.Department)
                .Include(u => u.Position)
                .Include(u => u.TeamMembers).ThenInclude(tm => tm.Team)
                .FirstOrDefaultAsync(u => u.UserId == userId);
        }

        public async Task ChangePasswordAsync(int userId, string currentPassword, string newPassword)
        {
            User user = await context.Users.FindAsync(userId)
                ?? throw new ServiceException("Пользователь не найден.");

            if (!PasswordHasher.Verify(currentPassword ?? string.Empty, user.PasswordHash, user.PasswordSalt))
            {
                throw new ServiceException("Неверный текущий пароль.");
            }
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            {
                throw new ServiceException("Новый пароль должен содержать минимум 6 символов.");
            }
            if (PasswordHasher.Verify(newPassword, user.PasswordHash, user.PasswordSalt))
            {
                throw new ServiceException("Новый пароль должен отличаться от текущего.");
            }

            (byte[] hash, byte[] salt) = PasswordHasher.Hash(newPassword);
            user.PasswordHash = hash;
            user.PasswordSalt = salt;
            await context.SaveChangesAsync();
        }

        public async Task ResetPasswordByAdminAsync(int actorId, int targetUserId, string newPassword)
        {
            await EnsureAnyRoleAsync(actorId, "Администратор");

            User user = await context.Users.FindAsync(targetUserId)
                ?? throw new ServiceException("Пользователь не найден.");

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            {
                throw new ServiceException("Новый пароль должен содержать минимум 6 символов.");
            }

            (byte[] hash, byte[] salt) = PasswordHasher.Hash(newPassword);
            user.PasswordHash = hash;
            user.PasswordSalt = salt;
            await context.SaveChangesAsync();
        }

        public async Task BlockAsync(int actorId, int userId)
        {
            // Блокировать пользователей может только администратор
            await EnsureAnyRoleAsync(actorId, "Администратор");

            if (actorId == userId)
            {
                throw new ServiceException("Нельзя заблокировать собственную учётную запись.");
            }


            User user = await GetUserWithRolesAsync(userId);

            if (user.Status == AccountStatus.Blocked)
            {
                throw new ServiceException("Учётная запись уже заблокирована.");
            }

            // Нельзя оставить систему без последнего активного администратора
            if (user.UserRoles.Any(ur => ur.Role != null && ur.Role.Name == "Администратор"))
            {
                int otherActiveAdmins = await context.Users.CountAsync(u =>
                    u.UserId != userId &&
                    u.Status == AccountStatus.Active &&
                    u.UserRoles.Any(ur => ur.Role != null && ur.Role.Name == "Администратор"));
                if (otherActiveAdmins == 0)
                {
                    throw new ServiceException("Нельзя заблокировать последнего активного администратора.");
                }
            }

            user.Status = AccountStatus.Blocked;
            await context.SaveChangesAsync();
        }

        public async Task UnblockAsync(int actorId, int userId)
        {
            // Разблокировать пользователей может только администратор
            await EnsureAnyRoleAsync(actorId, "Администратор");

            User user = await context.Users.FindAsync(userId)
                ?? throw new ServiceException("Пользователь не найден.");
            if (user.Status == AccountStatus.Active)
            {
                throw new ServiceException("Учётная запись уже активна.");
            }

            user.Status = AccountStatus.Active;
            await context.SaveChangesAsync();
        }

        // Редактирование своего профиля: пользователь выступает от собственного имени
        public Task UpdateProfileAsync(int userId, string fullName, string email, string? phone, int? departmentId, int? positionId)
        {
            return UpdateProfileAsync(userId, userId, fullName, email, phone, departmentId, positionId);
        }

        // Редактирование профиля с проверкой прав: свой профиль или любой для администратора
        public async Task UpdateProfileAsync(int actorId, int userId, string fullName, string email, string? phone, int? departmentId, int? positionId)
        {
            await EnsureCanEditProfileAsync(actorId, userId);

            User user = await context.Users.FindAsync(userId)
                ?? throw new ServiceException("Пользователь не найден.");

            // Сначала проверяем новые данные, и только потом меняем пользователя
            fullName = (fullName ?? string.Empty).Trim();
            email = (email ?? string.Empty).Trim();
            phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

            if (fullName.Length == 0 || fullName.Length > 150)
            {
                throw new ServiceException("Укажите ФИО (не более 150 символов).");
            }
            if (!EmailRegex.IsMatch(email) || email.Length > 150)
            {
                throw new ServiceException("Некорректный email.");
            }
            if (await context.Users.AnyAsync(u => u.UserId != userId && u.Email == email))
            {
                throw new ServiceException($"Email «{email}» уже используется.");
            }
            if (phone != null && !IsValidPhone(phone))
            {
                throw new ServiceException("Некорректный номер телефона.");
            }
            if (departmentId != null && !await context.Departments.AnyAsync(d => d.DepartmentId == departmentId))
            {
                throw new ServiceException("Подразделение не найдено.");
            }
            if (positionId != null && !await context.Positions.AnyAsync(p => p.PositionId == positionId))
            {
                throw new ServiceException("Должность не найдена.");
            }

            user.FullName = fullName;
            user.Email = email;
            user.Phone = phone;
            user.DepartmentId = departmentId;
            user.PositionId = positionId;
            await context.SaveChangesAsync();
        }

        public Task SetPhotoAsync(int userId, byte[] data, string contentType)
        {
            return SetPhotoAsync(userId, userId, data, contentType);
        }

        public async Task SetPhotoAsync(int actorId, int userId, byte[] data, string contentType)
        {
            await EnsureCanEditProfileAsync(actorId, userId);

            // Проверяем размер, формат и существование пользователя
            if (data == null || data.Length == 0)
            {
                throw new ServiceException("Файл фото пуст.");
            }
            if (data.Length > MaxPhotoBytes)
            {
                throw new ServiceException("Фото больше 2 МБ.");
            }
            contentType = (contentType ?? string.Empty).Trim().ToLowerInvariant();
            if (!AllowedPhotoTypes.Contains(contentType))
            {
                throw new ServiceException("Допустимые форматы фото: JPEG и PNG.");
            }
            if (!await context.Users.AnyAsync(u => u.UserId == userId))
            {
                throw new ServiceException("Пользователь не найден.");
            }

            // Если фото уже есть — заменяем, иначе добавляем новую запись
            UserPhoto? photo = await context.UserPhotos.FindAsync(userId);
            if (photo == null)
            {
                context.UserPhotos.Add(new UserPhoto
                {
                    UserId = userId,
                    ContentType = contentType,
                    Data = data
                });
            }
            else
            {
                photo.ContentType = contentType;
                photo.Data = data;
                photo.UpdatedAt = DateTime.Now;
            }

            await context.SaveChangesAsync();
        }

        public async Task<UserPhoto?> GetPhotoAsync(int userId)
        {
            // Фото только читаем, поэтому можно не отслеживать сущность
            return await context.UserPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId);
        }

        public async Task AssignRoleAsync(int actorId, int userId, string roleName)
        {
            // Назначать роли может только администратор
            await EnsureAnyRoleAsync(actorId, "Администратор");

            User user = await context.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.UserId == userId)
                ?? throw new ServiceException("Пользователь не найден.");
            Role role = await context.Roles.FirstOrDefaultAsync(r => r.Name == roleName)
                ?? throw new ServiceException($"Роль «{roleName}» не найдена.");

            // Повторно одну и ту же роль не назначаем
            if (user.UserRoles.Any(ur => ur.RoleId == role.RoleId))
            {
                throw new ServiceException("Эта роль уже назначена пользователю.");
            }

            user.UserRoles.Add(new UserRole { UserId = userId, RoleId = role.RoleId });
            await context.SaveChangesAsync();
        }

        public async Task RevokeRoleAsync(int actorId, int userId, string roleName)
        {
            await EnsureAnyRoleAsync(actorId, "Администратор");

            User user = await GetUserWithRolesAsync(userId);
            UserRole userRole = user.UserRoles.FirstOrDefault(ur =>
                ur.Role != null && string.Equals(ur.Role.Name, roleName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ServiceException($"У пользователя нет роли «{roleName}».");

            if (user.UserRoles.Count <= 1)
            {
                throw new ServiceException("Нельзя снять единственную роль пользователя.");
            }

            if (userRole.Role != null && userRole.Role.Name == "Администратор")
            {
                int otherActiveAdmins = await context.Users.CountAsync(u =>
                    u.UserId != userId &&
                    u.Status == AccountStatus.Active &&
                    u.UserRoles.Any(ur => ur.Role != null && ur.Role.Name == "Администратор"));
                if (otherActiveAdmins == 0)
                {
                    throw new ServiceException("Нельзя снять роль «Администратор» у последнего активного администратора.");
                }
            }

            user.UserRoles.Remove(userRole);
            await context.SaveChangesAsync();
        }


        public async Task AddToTeamAsync(int actorId, int teamId, int userId, string? teamRole = null)
        {
            // Добавлять в команду может администратор или руководитель
            await EnsureAnyRoleAsync(actorId, "Администратор", "Руководитель");

            // Проверяем команду, пользователя и повторное добавление
            if (!await context.Teams.AnyAsync(t => t.TeamId == teamId))
            {
                throw new ServiceException("Команда не найдена.");
            }
            if (!await context.Users.AnyAsync(u => u.UserId == userId))
            {
                throw new ServiceException("Пользователь не найден.");
            }
            if (await context.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == userId))
            {
                throw new ServiceException("Пользователь уже состоит в этой команде.");
            }

            teamRole = string.IsNullOrWhiteSpace(teamRole) ? null : teamRole.Trim();
            if (teamRole != null && teamRole.Length > 50)
            {
                throw new ServiceException("Роль в команде не должна превышать 50 символов.");
            }

            context.TeamMembers.Add(new TeamMember
            {
                TeamId = teamId,
                UserId = userId,
                TeamRole = teamRole
            });
            await context.SaveChangesAsync();
        }

        // Проверка прав на редактирование профиля и фото
        private async Task EnsureCanEditProfileAsync(int actorId, int userId)
        {
            User? actor = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == actorId);
            if (actor == null)
            {
                if (actorId == userId)
                {
                    throw new ServiceException("Пользователь не найден.");
                }
                throw new ServiceException("Недостаточно прав для редактирования профиля.");
            }
            if (actor.Status != AccountStatus.Active)
            {
                throw new ServiceException("Недостаточно прав для редактирования профиля.");
            }

            if (actorId != userId)
            {
                bool isAdmin = await context.Users.AnyAsync(u =>
                    u.UserId == actorId &&
                    u.UserRoles.Any(ur => ur.Role != null && ur.Role.Name == "Администратор"));
                if (!isAdmin)
                {
                    throw new ServiceException("Недостаточно прав. Редактировать можно только свой профиль.");
                }
            }
        }

        // Проверка прав: пользователь должен быть активен и иметь одну из указанных ролей
        private async Task EnsureAnyRoleAsync(int actorId, params string[] roleNames)
        {
            bool allowed = await context.Users.AnyAsync(u =>
                u.UserId == actorId &&
                u.Status == AccountStatus.Active &&
                u.UserRoles.Any(ur => ur.Role != null && roleNames.Contains(ur.Role.Name)));

            if (!allowed)
            {
                string required = string.Join(" или ", roleNames.Select(r => $"«{r}»"));
                throw new ServiceException($"Недостаточно прав. Требуется роль: {required}.");
            }
        }

        // Загружает пользователя вместе с ролями — нужно для проверки при блокировке
        private async Task<User> GetUserWithRolesAsync(int userId)
        {
            return await context.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u => u.UserId == userId)
                ?? throw new ServiceException("Пользователь не найден.");
        }
    }
}
