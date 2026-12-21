using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using Delta.Workspace.Data;
using Delta.Workspace.Models;
using Delta.Workspace.Views;
using TopWorkspace.Data;

namespace Delta.Workspace;

public partial class MainWindow : Window
{
    private readonly SqlBacklogStore store;
    private int activeTab;
    private bool sidebarCollapsed;
    private bool sidebarManuallySet;
    private bool darkTheme;
    private readonly DispatcherTimer toastTimer=new(){Interval=TimeSpan.FromSeconds(4)};
    private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeltaWorkspacePortable","settings.json");

    public MainWindow(SqlBacklogStore database, IReadOnlyList<ProjectOption> projects)
    {
        store = database;
        InitializeComponent();
        try { darkTheme=File.Exists(SettingsPath)&&JsonDocument.Parse(File.ReadAllText(SettingsPath)).RootElement.TryGetProperty("DarkTheme",out var saved)&&saved.GetBoolean(); } catch { darkTheme=false; }
        ApplyTheme();
        WorkspaceToast.Requested+=ShowToast;toastTimer.Tick+=(_,_)=>{ToastPanel.Visibility=Visibility.Collapsed;toastTimer.Stop();};Closed+=(_,_)=>WorkspaceToast.Requested-=ShowToast;
        RefreshUserBadge();
        ProjectPicker.ItemsSource = projects;
        ProjectPicker.SelectedIndex = 0;
    }

    private void RefreshUserBadge()
    {
        ICurrentUserService? current = App.Workspace?.CurrentUser;
        if (current == null || !current.IsAuthenticated) return;

        CurrentUserNameText.Text = $"{current.FullName} (ID {current.UserId})";
        CurrentUserRolesText.Text = string.Join(", ", current.Roles);
        AccountNav.Content = current.IsAdmin ? "Профиль и админ" : "Мой профиль";
    }

    private void OpenDashboard(object sender,RoutedEventArgs e){activeTab=0;ShowPage();}
    private void OpenKanban(object sender, RoutedEventArgs e) { activeTab = 4; ShowPage(); }

    private void OpenBacklog(object sender, RoutedEventArgs e) { activeTab = 1; ShowPage(); }
    private void OpenSprints(object sender, RoutedEventArgs e) { activeTab = 2; ShowPage(); }
    private void OpenAccount(object sender, RoutedEventArgs e) { activeTab = 3; ShowPage(); }
    private void ProjectChanged(object sender, SelectionChangedEventArgs e) => ShowPage();

    private void SwitchUser(object sender, RoutedEventArgs e)
    {
        if (App.Workspace == null) return;

        ModuleHost.Content = null;
        App.Workspace.Session.Logout();
        var auth = new AuthDialogWindow(App.Workspace) { Owner = this };
        if (auth.ShowDialog() == true && auth.IsAuthenticated)
        {
            ICurrentUserService current = App.Workspace.CurrentUser;
            store.SetAuthenticatedUser(current.GetRequiredUserId(), current.Login, current.FullName);
            RefreshUserBadge();
            activeTab = 0;
            ShowPage();
        }
        else if (!App.Workspace.CurrentUser.IsAuthenticated)
        {
            Close();
        }
    }

    private void ShowPage()
    {
        if (ProjectPicker?.SelectedItem is not ProjectOption project || ModuleHost is null) return;
        var active = new SolidColorBrush(Color.FromRgb(39, 77, 98));
        DashboardNav.Background = activeTab == 0 ? active : Brushes.Transparent;
        BacklogNav.Background = activeTab == 1 ? active : Brushes.Transparent;
        SprintNav.Background = activeTab == 2 ? active : Brushes.Transparent;
        AccountNav.Background = activeTab == 3 ? active : Brushes.Transparent;
        KanbanNav.Background = activeTab == 4 ? active : Brushes.Transparent;

        if (activeTab == 3 && App.Workspace != null)
        {
            ModuleHost.Content = new AccountAndAdminView(App.Workspace,store, () =>
            {
                ICurrentUserService current = App.Workspace.CurrentUser;
                store.SetAuthenticatedUser(current.GetRequiredUserId(), current.Login, current.FullName);
                RefreshUserBadge();
            });
            return;
        }

        UserControl page = activeTab switch
        {
            0 => new DashboardView(store,project),
            2 => new SprintsView(store, project),
            4 => new Top.Workspace.Wpf.KanbanBoardView(store.DatabasePath, project.Id, store.ActorId),
            1 => new BacklogView(store, project),
            _ => new DashboardView(store,project)
        };
        ModuleHost.Content=page;page.Opacity=0;page.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(170)));
    }

    private void Window_Loaded(object sender,RoutedEventArgs e)=>SetSidebarCollapsed(ActualWidth<1120);
    private void Window_SizeChanged(object sender,SizeChangedEventArgs e)
    {
        if(sidebarManuallySet)return;
        if(ActualWidth<1120)SetSidebarCollapsed(true);
        else if(ActualWidth>1200)SetSidebarCollapsed(false);
    }

    private void ToggleSidebar(object sender,RoutedEventArgs e)
    {
        sidebarManuallySet=true;SetSidebarCollapsed(!sidebarCollapsed);
    }
    private void SetSidebarCollapsed(bool collapsed)
    {
        sidebarCollapsed=collapsed;SidebarColumn.Width=new GridLength(sidebarCollapsed?68:224);SidebarDock.Margin=new Thickness(sidebarCollapsed?8:16,25,sidebarCollapsed?8:16,20);
        var entries=new[]{(DashboardNav,"◫","Обзор проекта"),(BacklogNav,"≡","Бэклог продукта"),(KanbanNav,"▦","Канбан"),(SprintNav,"◷","Спринты"),(AccountNav,"◎","Профиль и доступ")};
        foreach(var (button,icon,label) in entries){button.Content=sidebarCollapsed?icon:label;button.ToolTip=label;button.HorizontalContentAlignment=sidebarCollapsed?HorizontalAlignment.Center:HorizontalAlignment.Left;}
        BrandTitle.Visibility=sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;BrandSubtitle.Visibility=sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;SectionLabel.Visibility=sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;SwitchUserButton.Content=sidebarCollapsed?"↪":"Сменить пользователя";SwitchUserButton.HorizontalContentAlignment=sidebarCollapsed?HorizontalAlignment.Center:HorizontalAlignment.Left;SwitchUserButton.ToolTip="Сменить пользователя";
        CurrentUserNameText.Visibility=sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;CurrentUserRolesText.Visibility=sidebarCollapsed?Visibility.Collapsed:Visibility.Visible;
    }
    private void OpenNotifications(object sender,RoutedEventArgs e)
    {
        if(ProjectPicker.SelectedItem is ProjectOption project)new NotificationCenterWindow(store,project.Id).ShowDialog();
    }
    private void ShowToast(string message,bool isError)
    {
        ToastText.Text=message;ToastPanel.Background=Brush(isError?"#B42342":"#176A43");ToastPanel.Visibility=Visibility.Visible;toastTimer.Stop();toastTimer.Start();
    }
    private void ToggleTheme(object sender,RoutedEventArgs e)
    {
        darkTheme=!darkTheme;ApplyTheme();try{Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);File.WriteAllText(SettingsPath,JsonSerializer.Serialize(new{DarkTheme=darkTheme}));}catch{}
    }
    private void ApplyTheme()
    {
        var r=Application.Current.Resources;
        r["Ink"]=Brush(darkTheme?"#ECF1F8":"#17243B");r["Muted"]=Brush(darkTheme?"#A9B6C8":"#526178");r["Surface"]=Brush(darkTheme?"#202A39":"#FFFFFF");r["ButtonSurface"]=Brush(darkTheme?"#354256":"#E9EDF5");r["Line"]=Brush(darkTheme?"#39475A":"#DCE2ED");r["Sidebar"]=Brush(darkTheme?"#0C1420":"#17243B");r["Accent"]=Brush(darkTheme?"#8175F1":"#6557D8");r["PageBackground"]=Brush(darkTheme?"#141C28":"#F4F6FB");
        ThemeButton.Content=darkTheme?"Светлая тема":"Тёмная тема";
    }
    private static SolidColorBrush Brush(string value)=>new((Color)ColorConverter.ConvertFromString(value));
}
