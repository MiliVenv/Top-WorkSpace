namespace TopWorkspace.Data
{
    // Статус учётной записи: 1 — активна, 2 — заблокирована
    public enum AccountStatus : byte
    {
        Active = 1,
        Blocked = 2
    }

    // Роль пользователя (таблица Roles)
    public class Role
    {
        public int RoleId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
        public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
    }

    // Право доступа (таблица Permissions)
    public class Permission
    {
        public int PermissionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
    }

    // Связь «роль — право» (таблица RolePermissions, многие ко многим)
    public class RolePermission
    {
        public int RoleId { get; set; }
        public Role? Role { get; set; }

        public int PermissionId { get; set; }
        public Permission? Permission { get; set; }
    }

    // Журнал критических действий администраторов (таблица SecurityAuditLogs)
    public class SecurityAuditLog
    {
        public int LogId { get; set; }

        public int? ActorUserId { get; set; }
        public User? ActorUser { get; set; }

        public int? TargetUserId { get; set; }
        public User? TargetUser { get; set; }

        public string Action { get; set; } = string.Empty;
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // Подразделение (таблица Departments)
    public class Department
    {
        public int DepartmentId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        public ICollection<User> Users { get; set; } = new List<User>();
    }

    // Должность (таблица Positions)
    public class Position
    {
        public int PositionId { get; set; }
        public string Name { get; set; } = string.Empty;

        public ICollection<User> Users { get; set; } = new List<User>();
    }

    // Пользователь (таблица Users)
    public class User
    {
        public int UserId { get; set; }
        public string Login { get; set; } = string.Empty;

        // Пароль не хранится открытым текстом: только хеш PBKDF2 и соль
        public byte[] PasswordHash { get; set; } = Array.Empty<byte>();
        public byte[] PasswordSalt { get; set; } = Array.Empty<byte>();

        public string FullName { get; set; } = string.Empty;
        public AccountStatus Status { get; set; } = AccountStatus.Active;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }

        public int? DepartmentId { get; set; }
        public Department? Department { get; set; }

        public int? PositionId { get; set; }
        public Position? Position { get; set; }

        public UserPhoto? Photo { get; set; }
        public DateTime CreatedAt { get; set; }

        public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
        public ICollection<TeamMember> TeamMembers { get; set; } = new List<TeamMember>();
    }

    // Фото пользователя (таблица UserPhotos, связь 1:1)
    public class UserPhoto
    {
        public int UserId { get; set; }
        public User? User { get; set; }

        public string ContentType { get; set; } = string.Empty;
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public DateTime UpdatedAt { get; set; }
    }

    // Связь «пользователь — роль» (таблица UserRoles, многие ко многим)
    public class UserRole
    {
        public int UserId { get; set; }
        public User? User { get; set; }

        public int RoleId { get; set; }
        public Role? Role { get; set; }

        public DateTime AssignedAt { get; set; }
    }

    // Команда (таблица Teams)
    public class Team
    {
        public int TeamId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }

        public ICollection<TeamMember> Members { get; set; } = new List<TeamMember>();
    }

    // Членство пользователя в команде (таблица TeamMembers, многие ко многим)
    public class TeamMember
    {
        public int TeamId { get; set; }
        public Team? Team { get; set; }

        public int UserId { get; set; }
        public User? User { get; set; }

        // Роль внутри команды, например «Руководитель» или «Участник»
        public string? TeamRole { get; set; }
        public DateTime JoinedAt { get; set; }
    }
}
