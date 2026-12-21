namespace TopWorkspace.Data
{
    public interface ICurrentUserService
    {
        bool IsAuthenticated { get; }
        int? UserId { get; }
        User? CurrentUser { get; }
        string FullName { get; }
        string Login { get; }

        IReadOnlyList<string> Roles { get; }
        IReadOnlyList<int> TeamIds { get; }

        bool IsAdmin { get; }
        bool IsManager { get; }
        bool IsEmployee { get; }

        int GetRequiredUserId();
        bool HasRole(string roleName);
        bool HasAnyRole(params string[] roleNames);
        bool IsInTeam(int teamId);

        void EnsureAuthenticated();
        void EnsureRole(string roleName);
        void EnsureAnyRole(params string[] roleNames);
    }

    public class CurrentUserService : ICurrentUserService
    {
        private readonly UserSession session;

        public CurrentUserService(UserSession session)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public bool IsAuthenticated => session.IsAuthenticated;
        public int? UserId => session.UserId;
        public User? CurrentUser => session.CurrentUser;
        public string FullName => session.CurrentUser?.FullName ?? string.Empty;
        public string Login => session.CurrentUser?.Login ?? string.Empty;

        public IReadOnlyList<string> Roles =>
            session.CurrentUser == null
                ? Array.Empty<string>()
                : session.CurrentUser.UserRoles
                    .Select(ur => ur.Role?.Name)
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Cast<string>()
                    .Distinct()
                    .ToList();

        public IReadOnlyList<int> TeamIds =>
            session.CurrentUser == null
                ? Array.Empty<int>()
                : session.CurrentUser.TeamMembers
                    .Select(tm => tm.TeamId)
                    .Distinct()
                    .ToList();

        public bool IsAdmin => HasRole("Администратор");
        public bool IsManager => HasRole("Руководитель");
        public bool IsEmployee => HasAnyRole("Сотрудник", "Пользователь");

        public int GetRequiredUserId()
        {
            EnsureAuthenticated();
            return session.UserId!.Value;
        }

        public bool HasRole(string roleName) => session.HasRole(roleName);

        public bool HasAnyRole(params string[] roleNames) =>
            session.CurrentUser != null &&
            roleNames != null &&
            roleNames.Any(r => session.HasRole(r));

        public bool IsInTeam(int teamId) =>
            session.CurrentUser != null &&
            session.CurrentUser.TeamMembers.Any(tm => tm.TeamId == teamId);

        public void EnsureAuthenticated()
        {
            if (!session.IsAuthenticated || session.CurrentUser == null)
            {
                throw new ServiceException("Требуется авторизация в системе.");
            }
            if (session.CurrentUser.Status != AccountStatus.Active)
            {
                throw new ServiceException("Учётная запись заблокирована.");
            }
        }

        public void EnsureRole(string roleName)
        {
            EnsureAuthenticated();
            if (!HasRole(roleName))
            {
                throw new ServiceException($"Доступ запрещён. Требуется роль: «{roleName}».");
            }
        }

        public void EnsureAnyRole(params string[] roleNames)
        {
            EnsureAuthenticated();
            if (!HasAnyRole(roleNames))
            {
                string required = string.Join(" или ", roleNames.Select(r => $"«{r}»"));
                throw new ServiceException($"Доступ запрещён. Требуется роль: {required}.");
            }
        }
    }
}
