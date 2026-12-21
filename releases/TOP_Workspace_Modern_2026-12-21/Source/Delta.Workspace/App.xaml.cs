using System.Windows;
using Delta.Workspace.Data;
using Delta.Workspace.Views;
using TopWorkspace.Data;
using Top.Workspace.Core.Data;

namespace Delta.Workspace;

public partial class App : Application
{
    public static WorkspaceAccessContext? Workspace { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        try
        {
            Workspace = new WorkspaceAccessContext();
            await Workspace.InitializeAsync();

            var store = new SqlBacklogStore();
            using (var kanbanDatabase = new DatabaseConnection(store.DatabasePath))
            {
                kanbanDatabase.Open();
                DatabaseInitializer.Initialize(kanbanDatabase);
            }
            store.SyncExistingTasks();
            var auth = new AuthDialogWindow(Workspace);

            if (auth.ShowDialog() == true && auth.IsAuthenticated)
            {
                ICurrentUserService current = Workspace.CurrentUser;
                store.SetAuthenticatedUser(current.GetRequiredUserId(), current.Login, current.FullName);

                var main = new MainWindow(store, store.Projects);
                MainWindow = main;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                main.Show();
            }
            else
            {
                Shutdown();
            }
        }
        catch (Exception ex)
        {
            Delta.Workspace.WorkspaceDialog.Show(ex.Message, "Ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (Workspace != null)
        {
            await Workspace.DisposeAsync();
        }
        base.OnExit(e);
    }
}
