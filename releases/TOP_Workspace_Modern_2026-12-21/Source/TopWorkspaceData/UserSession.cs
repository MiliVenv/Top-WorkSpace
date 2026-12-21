namespace TopWorkspace.Data
{
    // Сессия текущего пользователя: через неё остальные модули узнают, кто вошёл в систему
    public class UserSession
    {
        private readonly UserService service;

        public UserSession(UserService service)
        {
            this.service = service;
        }

        // Текущий пользователь и его идентификатор для других подсистем
        public User? CurrentUser { get; private set; }
        public int? UserId => CurrentUser?.UserId;
        public bool IsAuthenticated => CurrentUser != null;

        public async Task<User> LoginAsync(string login, string password)
        {
            // Сначала проверяем данные, и только потом меняем текущего пользователя
            User user = await service.AuthenticateAsync(login, password);
            CurrentUser = user;
            return user;
        }

        public void Logout()
        {
            CurrentUser = null;
        }

        // Перечитывает профиль из базы, например после редактирования
        public async Task RefreshAsync()
        {
            if (CurrentUser == null)
            {
                return;
            }

            User? actual = await service.GetUserAsync(CurrentUser.UserId);
            if (actual != null)
            {
                CurrentUser = actual;
            }
        }

        public bool HasRole(string roleName)
        {
            return CurrentUser != null && CurrentUser.UserRoles.Any(ur => ur.Role?.Name == roleName);
        }
    }
}
