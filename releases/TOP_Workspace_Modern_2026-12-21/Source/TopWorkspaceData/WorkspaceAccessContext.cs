using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TopWorkspace.Data
{
    public sealed class WorkspaceAccessContext : IAsyncDisposable
    {
        public AppDbContext DbContext { get; }
        public UserService Users { get; }
        public UserSession Session { get; }
        public ICurrentUserService CurrentUser { get; }

        public WorkspaceAccessContext(string? connectionString = null)
        {
            DbContext = string.IsNullOrWhiteSpace(connectionString)
                ? new AppDbContext()
                : new AppDbContext(connectionString);

            Users = new UserService(DbContext);
            Session = new UserSession(Users);
            CurrentUser = new CurrentUserService(Session);
        }

        public async Task InitializeAsync()
        {
            await DbInitializer.InitializeAsync(DbContext);
        }

        public ValueTask DisposeAsync()
        {
            return DbContext.DisposeAsync();
        }
    }
}

