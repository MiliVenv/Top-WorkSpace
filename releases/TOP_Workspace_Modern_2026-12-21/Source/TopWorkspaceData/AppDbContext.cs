using Microsoft.EntityFrameworkCore;

namespace TopWorkspace.Data
{
    // Контекст EF Core: через него приложение работает с базой SQLite
    public class AppDbContext: DbContext
    {
        // Файл базы создаётся рядом с запущенным приложением
        public const string DefaultConnectionString = "Data Source=topworkspace.db";

        private readonly string connectionString;

        public AppDbContext()
            : this(DefaultConnectionString)
        {
        }

        public AppDbContext(string connectionString)
        {
            this.connectionString = connectionString;
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<UserRole> UserRoles => Set<UserRole>();
        public DbSet<Department> Departments => Set<Department>();
        public DbSet<Position> Positions => Set<Position>();
        public DbSet<UserPhoto> UserPhotos => Set<UserPhoto>();
        public DbSet<Team> Teams => Set<Team>();
        public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
        public DbSet<Permission> Permissions => Set<Permission>();
        public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
        public DbSet<SecurityAuditLog> SecurityAuditLogs => Set<SecurityAuditLog>();

        // Подключение к файлу SQLite
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite(connectionString);
        }

        // Описание таблиц, связей, ограничений и индексов
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Справочник ролей
            modelBuilder.Entity<Role>(e =>
            {
                e.ToTable("Roles");
                e.HasKey(x => x.RoleId);
                e.Property(x => x.Name).HasMaxLength(50).IsRequired();
                e.Property(x => x.Description).HasMaxLength(255);
                e.HasIndex(x => x.Name).IsUnique();
            });

            // Справочник подразделений
            modelBuilder.Entity<Department>(e =>
            {
                e.ToTable("Departments");
                e.HasKey(x => x.DepartmentId);
                e.Property(x => x.Name).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(255);
                e.HasIndex(x => x.Name).IsUnique();
            });

            // Справочник должностей
            modelBuilder.Entity<Position>(e =>
            {
                e.ToTable("Positions");
                e.HasKey(x => x.PositionId);
                e.Property(x => x.Name).HasMaxLength(100).IsRequired();
                e.HasIndex(x => x.Name).IsUnique();
            });

            // Пользователи и проверки целостности на уровне базы
            modelBuilder.Entity<User>(e =>
            {
                e.ToTable("Users", t =>
                {
                    // Статус только 1 или 2, email содержит @ и точку, логин не короче 3 символов
                    t.HasCheckConstraint("CK_Users_Status", "\"Status\" IN (1, 2)");
                    t.HasCheckConstraint("CK_Users_Email", "\"Email\" LIKE '%_@_%._%'");
                    t.HasCheckConstraint("CK_Users_Login", "length(\"Login\") >= 3");
                });
                e.HasKey(x => x.UserId);

                e.Property(x => x.Login).HasMaxLength(50).IsRequired();
                e.Property(x => x.PasswordHash).HasMaxLength(64).IsRequired();
                e.Property(x => x.PasswordSalt).HasMaxLength(16).IsRequired();
                e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
                e.Property(x => x.Status).HasConversion<byte>().HasDefaultValue(AccountStatus.Active);
                e.Property(x => x.Email).HasMaxLength(150).IsRequired();
                e.Property(x => x.Phone).HasMaxLength(20);
                e.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

                e.HasIndex(x => x.Login).IsUnique();
                e.HasIndex(x => x.Email).IsUnique();
                e.HasIndex(x => x.Status);

                e.HasOne(x => x.Department).WithMany(d => d.Users)
                    .HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Position).WithMany(p => p.Users)
                    .HasForeignKey(x => x.PositionId).OnDelete(DeleteBehavior.Restrict);
            });

            // Фото вынесено в отдельную таблицу, чтобы не загружать его вместе с пользователем
            modelBuilder.Entity<UserPhoto>(e =>
            {
                e.ToTable("UserPhotos");
                e.HasKey(x => x.UserId);
                e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
                e.Property(x => x.Data).IsRequired();
                e.Property(x => x.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

                e.HasOne(x => x.User).WithOne(u => u.Photo)
                    .HasForeignKey<UserPhoto>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            // Связь пользователей и ролей (многие ко многим)
            modelBuilder.Entity<UserRole>(e =>
            {
                e.ToTable("UserRoles");
                e.HasKey(x => new { x.UserId, x.RoleId });
                e.Property(x => x.AssignedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

                e.HasOne(x => x.User).WithMany(u => u.UserRoles)
                    .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Role).WithMany(r => r.UserRoles)
                    .HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(x => x.RoleId);
            });

            // Команды
            modelBuilder.Entity<Team>(e =>
            {
                e.ToTable("Teams");
                e.HasKey(x => x.TeamId);
                e.Property(x => x.Name).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(255);
                e.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                e.HasIndex(x => x.Name).IsUnique();
            });

            // Состав команд (многие ко многим)
            modelBuilder.Entity<TeamMember>(e =>
            {
                e.ToTable("TeamMembers");
                e.HasKey(x => new { x.TeamId, x.UserId });
                e.Property(x => x.TeamRole).HasMaxLength(50);
                e.Property(x => x.JoinedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

                e.HasOne(x => x.Team).WithMany(t => t.Members)
                    .HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany(u => u.TeamMembers)
                    .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(x => x.UserId);
            });

            // Справочник прав доступа с уникальным кодом права
            modelBuilder.Entity<Permission>(e =>
            {
                e.ToTable("Permissions");
                e.HasKey(x => x.PermissionId);
                e.Property(x => x.Code).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(255).IsRequired();
                e.HasIndex(x => x.Code).IsUnique();
            });

            // Связь ролей и прав (многие ко многим)
            modelBuilder.Entity<RolePermission>(e =>
            {
                e.ToTable("RolePermissions");
                e.HasKey(x => new { x.RoleId, x.PermissionId });
                e.HasOne(x => x.Role).WithMany(r => r.RolePermissions)
                    .HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Permission).WithMany(p => p.RolePermissions)
                    .HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(x => x.PermissionId);
            });

            // Журнал критических действий администраторов
            modelBuilder.Entity<SecurityAuditLog>(e =>
            {
                e.ToTable("SecurityAuditLogs");
                e.HasKey(x => x.LogId);
                e.Property(x => x.Action).HasMaxLength(100).IsRequired();
                e.Property(x => x.Details).HasMaxLength(1000);
                e.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

                e.HasOne(x => x.ActorUser).WithMany()
                    .HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.TargetUser).WithMany()
                    .HasForeignKey(x => x.TargetUserId).OnDelete(DeleteBehavior.SetNull);
                e.HasIndex(x => x.ActorUserId);
                e.HasIndex(x => x.TargetUserId);
                e.HasIndex(x => x.CreatedAt);
            });
        }
    }
}
