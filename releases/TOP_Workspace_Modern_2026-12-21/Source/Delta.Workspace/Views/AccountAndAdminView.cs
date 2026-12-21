using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using Delta.Workspace.Data;
using TopWorkspace.Data;

namespace Delta.Workspace.Views;

public sealed class AccountAndAdminView : UserControl
{
    private readonly WorkspaceAccessContext workspace;
    private readonly SqlBacklogStore scrumStore;
    private readonly Action onProfileChanged;

    public AccountAndAdminView(WorkspaceAccessContext workspace,SqlBacklogStore scrumStore, Action onProfileChanged)
    {
        this.workspace = workspace;
        this.scrumStore=scrumStore;
        this.onProfileChanged = onProfileChanged;

        ICurrentUserService currentUser = workspace.CurrentUser;
        currentUser.EnsureAuthenticated();

        var tabs = new TabControl();

        tabs.Items.Add(new TabItem { Header = "Мой профиль и пароль", Content = BuildProfileAndPasswordTab() });

        if (currentUser.IsManager || currentUser.IsAdmin)
        {
            tabs.Items.Add(new TabItem { Header = "Команды (Руководитель / Админ)", Content = BuildTeamsTab() });
        }

        if (currentUser.IsAdmin)
        {
            tabs.Items.Add(new TabItem { Header = "Администрирование", Content = BuildAdminTab() });
        }

        Content = tabs;
    }

    private UIElement BuildProfileAndPasswordTab()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var wrap = new WrapPanel { Margin = new Thickness(12) };
        var current = workspace.CurrentUser;
        var user = current.CurrentUser ?? throw new InvalidOperationException("Войдите в систему.");
        var profileCard = new StackPanel { Width = 390, Margin = new Thickness(0,0,14,14) };
        var passwordCard = new StackPanel { Width = 350, Margin = new Thickness(0,0,14,14) };
        wrap.Children.Add(Card(profileCard)); wrap.Children.Add(Card(passwordCard));
        scroll.Content = wrap;
        profileCard.Children.Add(new TextBlock { Text="Мой профиль", FontSize=21, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,12) });
        var avatarText = new TextBlock { Text=string.IsNullOrWhiteSpace(user.FullName)?"?":user.FullName[..1].ToUpperInvariant(), FontSize=28, FontWeight=FontWeights.Bold, Foreground=System.Windows.Media.Brushes.White, HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center };
        var avatarImage = new Image { Width=64, Height=64, Stretch=System.Windows.Media.Stretch.UniformToFill, Visibility=Visibility.Collapsed };
        var avatar = new Border { Width=68, Height=68, CornerRadius=new CornerRadius(34), Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(101,87,216)), HorizontalAlignment=HorizontalAlignment.Left, Child=avatarText, Margin=new Thickness(0,0,0,12) };
        profileCard.Children.Add(avatar);
        async Task LoadPhoto()
        {
            var photo=await workspace.Users.GetPhotoAsync(user.UserId);
            if(photo?.Data is not {Length:>0}) { avatar.Child=avatarText; return; }
            var image=new System.Windows.Media.Imaging.BitmapImage();
            using(var memory=new MemoryStream(photo.Data)) { image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;image.StreamSource=memory;image.EndInit(); }
            avatarImage.Source=image;avatarImage.Visibility=Visibility.Visible;avatar.Child=avatarImage;
        }
        avatar.Loaded += async (_,_) => { try { await LoadPhoto(); } catch { avatar.Child=avatarText; } };
        profileCard.Children.Add(new TextBlock { Text=$"Логин: {current.Login} · роли: {string.Join(", ",current.Roles)}", Foreground=System.Windows.Media.Brushes.DimGray, Margin=new Thickness(0,0,0,12) });
        var nameBox=new TextBox { Text=user.FullName }; profileCard.Children.Add(Label("ФИО"));profileCard.Children.Add(nameBox);
        var emailBox=new TextBox { Text=user.Email }; profileCard.Children.Add(Label("Email"));profileCard.Children.Add(emailBox);
        var phoneBox=new TextBox { Text=user.Phone ?? "" }; profileCard.Children.Add(Label("Телефон"));profileCard.Children.Add(phoneBox);
        var departments=workspace.DbContext.Departments.AsNoTracking().OrderBy(x=>x.Name).ToList();
        var department=new ComboBox { ItemsSource=departments,DisplayMemberPath="Name",SelectedValuePath="DepartmentId",SelectedValue=user.DepartmentId };
        profileCard.Children.Add(Label("Подразделение"));profileCard.Children.Add(department);
        var positions=workspace.DbContext.Positions.AsNoTracking().OrderBy(x=>x.Name).ToList();
        var position=new ComboBox { ItemsSource=positions,DisplayMemberPath="Name",SelectedValuePath="PositionId",SelectedValue=user.PositionId };
        profileCard.Children.Add(Label("Должность"));profileCard.Children.Add(position);
        var save=new Button { Content="Сохранить профиль", Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(101,87,216)), Foreground=System.Windows.Media.Brushes.White, Margin=new Thickness(0,15,0,4) };
        save.Click += async (_,_) =>
        {
            try
            {
                await workspace.Users.UpdateProfileAsync(user.UserId,nameBox.Text,emailBox.Text,phoneBox.Text,department.SelectedValue as int?,position.SelectedValue as int?);
                await workspace.Session.RefreshAsync();onProfileChanged();avatarText.Text=nameBox.Text.Length>0?nameBox.Text[..1].ToUpperInvariant():"?";
                Delta.Workspace.WorkspaceDialog.Show("Профиль сохранён.","Готово",MessageBoxButton.OK,MessageBoxImage.Information);
            }
            catch(Exception ex){Delta.Workspace.WorkspaceDialog.Show(ex.Message,"Профиль",MessageBoxButton.OK,MessageBoxImage.Warning);}
        };
        profileCard.Children.Add(save);
        var photoButton=new Button { Content="Загрузить фотографию" };
        photoButton.Click += async (_,_) =>
        {
            var dialog=new OpenFileDialog{Filter="Изображения (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png"};
            if(dialog.ShowDialog()!=true)return;
            try
            {
                var bytes=await File.ReadAllBytesAsync(dialog.FileName);
                await workspace.Users.SetPhotoAsync(user.UserId,bytes,Path.GetExtension(dialog.FileName).Equals(".png",StringComparison.OrdinalIgnoreCase)?"image/png":"image/jpeg");
                await LoadPhoto();
            }
            catch(Exception ex){Delta.Workspace.WorkspaceDialog.Show(ex.Message,"Фотография",MessageBoxButton.OK,MessageBoxImage.Warning);}
        };
        profileCard.Children.Add(photoButton);
        passwordCard.Children.Add(new TextBlock { Text="Смена пароля", FontSize=21, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,12) });
        passwordCard.Children.Add(new TextBlock{Text="Пароль будет изменён только после проверки текущего пароля.",Foreground=System.Windows.Media.Brushes.DimGray,Margin=new Thickness(0,0,0,12)});
        var oldPassword=new PasswordBox{MinHeight=36};passwordCard.Children.Add(Label("Текущий пароль"));passwordCard.Children.Add(oldPassword);
        var newPassword=new PasswordBox{MinHeight=36};var newText=new TextBox{Visibility=Visibility.Collapsed};
        passwordCard.Children.Add(Label("Новый пароль"));passwordCard.Children.Add(newPassword);passwordCard.Children.Add(newText);
        var confirmPassword=new PasswordBox{MinHeight=36};var confirmText=new TextBox{Visibility=Visibility.Collapsed};
        passwordCard.Children.Add(Label("Повторите пароль"));passwordCard.Children.Add(confirmPassword);passwordCard.Children.Add(confirmText);
        var show=new CheckBox{Content="Показать новый пароль",Margin=new Thickness(0,12,0,8)};
        show.Checked+=(_,_)=>{newText.Text=newPassword.Password;confirmText.Text=confirmPassword.Password;newPassword.Visibility=confirmPassword.Visibility=Visibility.Collapsed;newText.Visibility=confirmText.Visibility=Visibility.Visible;};
        show.Unchecked+=(_,_)=>{newPassword.Password=newText.Text;confirmPassword.Password=confirmText.Text;newText.Visibility=confirmText.Visibility=Visibility.Collapsed;newPassword.Visibility=confirmPassword.Visibility=Visibility.Visible;};
        passwordCard.Children.Add(show);
        var change=new Button{Content="Изменить пароль",Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(101,87,216)),Foreground=System.Windows.Media.Brushes.White};
        change.Click+=async (_,_)=>
        {
            try
            {
                var next=show.IsChecked==true?newText.Text:newPassword.Password;
                var repeat=show.IsChecked==true?confirmText.Text:confirmPassword.Password;
                if(next!=repeat)throw new ServiceException("Новый пароль и подтверждение не совпадают.");
                await workspace.Users.ChangePasswordAsync(user.UserId,oldPassword.Password,next);
                oldPassword.Clear();newPassword.Clear();confirmPassword.Clear();newText.Clear();confirmText.Clear();
                Delta.Workspace.WorkspaceDialog.Show("Пароль изменён.","Готово",MessageBoxButton.OK,MessageBoxImage.Information);
            }
            catch(Exception ex){Delta.Workspace.WorkspaceDialog.Show(ex.Message,"Смена пароля",MessageBoxButton.OK,MessageBoxImage.Warning);}
        };
        passwordCard.Children.Add(change);
        return scroll;
    }
    private static Border Card(UIElement content)=>new(){Background=Application.Current.Resources["Surface"] as System.Windows.Media.Brush??System.Windows.Media.Brushes.White,BorderBrush=Application.Current.Resources["Line"] as System.Windows.Media.Brush??System.Windows.Media.Brushes.Gray,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(20),Margin=new Thickness(0,0,14,14),Child=content};
    private static TextBlock Label(string title)=>new(){Text=title,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,10,0,5)};

    private UIElement BuildTeamsTab()
    {
        var panel = new StackPanel { Margin = new Thickness(16), MaxWidth = 650, HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(new TextBlock { Text = "Добавление сотрудника в команду", FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });

        var teamsList = new ListBox { Height = 130, Margin = new Thickness(0, 0, 0, 12) };
        panel.Children.Add(teamsList);

        void ReloadTeams()
        {
            var teams = workspace.DbContext.Teams.AsNoTracking()
                .Include(t => t.Members).ThenInclude(m => m.User)
                .OrderBy(t => t.TeamId).ToList();
            teamsList.ItemsSource = teams.Select(t =>
                $"#{t.TeamId} {t.Name}: {string.Join(", ", t.Members.Select(m => $"{m.User?.FullName} ({m.TeamRole ?? "участник"})"))}").ToList();
        }
        ReloadTeams();

        var teamCombo = new ComboBox
        {
            ItemsSource = workspace.DbContext.Teams.AsNoTracking().OrderBy(t => t.TeamId).ToList(),
            DisplayMemberPath = "Name",
            SelectedValuePath = "TeamId",
            SelectedIndex = 0,
            Margin = new Thickness(0, 4, 0, 8)
        };
        var userCombo = new ComboBox
        {
            ItemsSource = workspace.DbContext.Users.AsNoTracking().OrderBy(u => u.UserId).ToList(),
            DisplayMemberPath = "FullName",
            SelectedValuePath = "UserId",
            SelectedIndex = 0,
            Margin = new Thickness(0, 4, 0, 8)
        };
        var roleInTeamBox = new TextBox { Text = "Участник", Margin = new Thickness(0, 4, 0, 12), Padding = new Thickness(5) };

        panel.Children.Add(new TextBlock { Text = "Команда:" });
        panel.Children.Add(teamCombo);
        panel.Children.Add(new TextBlock { Text = "Пользователь:" });
        panel.Children.Add(userCombo);
        panel.Children.Add(new TextBlock { Text = "Роль в команде:" });
        panel.Children.Add(roleInTeamBox);

        var addBtn = new Button { Content = "Добавить в команду", Padding = new Thickness(12, 7, 12, 7), HorizontalAlignment = HorizontalAlignment.Left };
        addBtn.Click += async (_, _) =>
        {
            try
            {
                workspace.CurrentUser.EnsureAnyRole("Администратор", "Руководитель");
                int teamId = (int)teamCombo.SelectedValue;
                int userId = (int)userCombo.SelectedValue;
                await workspace.Users.AddToTeamAsync(workspace.CurrentUser.GetRequiredUserId(), teamId, userId, roleInTeamBox.Text);
                ReloadTeams();
                Delta.Workspace.WorkspaceDialog.Show("Пользователь добавлен в команду.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ServiceException ex)
            {
                Delta.Workspace.WorkspaceDialog.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        panel.Children.Add(addBtn);

        return panel;
    }

    private UIElement BuildAdminTab()
    {
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var panel = new StackPanel { Margin = new Thickness(16), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };

        panel.Children.Add(new TextBlock { Text = "Управление учётными записями, ролями и паролями", FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });

        var usersGrid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            Height = 190,
            Margin = new Thickness(0, 0, 0, 14),
            SelectionMode = DataGridSelectionMode.Single
        };
        usersGrid.Columns.Add(new DataGridTextColumn { Header = "ID", Binding = new System.Windows.Data.Binding("Id"), Width = 45 });
        usersGrid.Columns.Add(new DataGridTextColumn { Header = "Логин", Binding = new System.Windows.Data.Binding("Login"), Width = 110 });
        usersGrid.Columns.Add(new DataGridTextColumn { Header = "ФИО", Binding = new System.Windows.Data.Binding("FullName"), Width = 220 });
        usersGrid.Columns.Add(new DataGridTextColumn { Header = "Статус", Binding = new System.Windows.Data.Binding("StatusText"), Width = 115 });
        usersGrid.Columns.Add(new DataGridTextColumn { Header = "Роли", Binding = new System.Windows.Data.Binding("RolesText"), Width = 240 });
        void ReloadUsers()
        {
            var list = workspace.DbContext.Users.AsNoTracking()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .OrderBy(u => u.UserId)
            .ToList()
            .Select(u => new UserRow
            {
                Id = u.UserId,
                Login = u.Login,
                FullName = u.FullName,
                StatusText = u.Status == AccountStatus.Active ? "Активна" : "Заблокирована",
                RolesText = string.Join(", ", u.UserRoles.Select(ur => ur.Role?.Name))
            }).ToList();
            usersGrid.ItemsSource = list;
            if (list.Count > 0) usersGrid.SelectedIndex = 0;
        }
        ReloadUsers();
        panel.Children.Add(usersGrid);
        int SelectedUserId() => (usersGrid.SelectedItem as UserRow)?.Id
        ?? throw new ServiceException("Выберите пользователя в таблице выше.");
        var blockRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        var blockBtn = new Button { Content = "Заблокировать выбранного", Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 8, 0) };
        blockBtn.Click += async (_, _) =>
        {
            try
            {
                workspace.CurrentUser.EnsureRole("Администратор");
                await workspace.Users.BlockAsync(workspace.CurrentUser.GetRequiredUserId(), SelectedUserId());
                ReloadUsers();
                Delta.Workspace.WorkspaceDialog.Show("Учётная запись заблокирована.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ServiceException ex) { Delta.Workspace.WorkspaceDialog.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        var unblockBtn = new Button { Content = "Разблокировать выбранного", Padding = new Thickness(10, 6, 10, 6) };
        unblockBtn.Click += async (_, _) =>
        {
            try
            {
                workspace.CurrentUser.EnsureRole("Администратор");
                await workspace.Users.UnblockAsync(workspace.CurrentUser.GetRequiredUserId(), SelectedUserId());
                ReloadUsers();
                Delta.Workspace.WorkspaceDialog.Show("Учётная запись разблокирована.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ServiceException ex) { Delta.Workspace.WorkspaceDialog.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        blockRow.Children.Add(blockBtn);
        blockRow.Children.Add(unblockBtn);
        panel.Children.Add(blockRow);
        var roleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        var roleCombo = new ComboBox
        {
            ItemsSource = workspace.DbContext.Roles.AsNoTracking().OrderBy(r => r.RoleId).Select(r => r.Name).ToList(),
            SelectedIndex = 0,
            Width = 180,
            Margin = new Thickness(0, 0, 8, 0)
        };
        var assignRoleBtn = new Button { Content = "Назначить роль", Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 8, 0) };
        assignRoleBtn.Click += async (_, _) =>
        {
            try
            {
                workspace.CurrentUser.EnsureRole("Администратор");
                int targetId = SelectedUserId();
                await workspace.Users.AssignRoleAsync(workspace.CurrentUser.GetRequiredUserId(), targetId, roleCombo.SelectedItem.ToString()!);
                if (targetId == workspace.CurrentUser.UserId) await workspace.Session.RefreshAsync();
                ReloadUsers();
                onProfileChanged();
                Delta.Workspace.WorkspaceDialog.Show("Роль назначена.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ServiceException ex) { Delta.Workspace.WorkspaceDialog.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        var revokeRoleBtn = new Button { Content = "Снять роль", Padding = new Thickness(10, 6, 10, 6) };
        revokeRoleBtn.Click += async (_, _) =>
        {
            try
            {
                workspace.CurrentUser.EnsureRole("Администратор");
                int targetId = SelectedUserId();
                await workspace.Users.RevokeRoleAsync(workspace.CurrentUser.GetRequiredUserId(), targetId, roleCombo.SelectedItem.ToString()!);
                if (targetId == workspace.CurrentUser.UserId) await workspace.Session.RefreshAsync();
                ReloadUsers();
                onProfileChanged();
                Delta.Workspace.WorkspaceDialog.Show("Роль снята.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ServiceException ex) { Delta.Workspace.WorkspaceDialog.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        roleRow.Children.Add(roleCombo);
        roleRow.Children.Add(assignRoleBtn);
        roleRow.Children.Add(revokeRoleBtn);
        panel.Children.Add(roleRow);
        var resetRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 18) };
        var resetPassBox = new PasswordBox { Width = 200, Padding = new Thickness(5), Margin = new Thickness(0, 0, 8, 0) };
        var resetPassBtn = new Button { Content = "Сбросить пароль выбранному (мин. 6 симв.)", Padding = new Thickness(10, 6, 10, 6) };
        resetPassBtn.Click += async (_, _) =>
        {
            try
            {
                workspace.CurrentUser.EnsureRole("Администратор");
                await workspace.Users.ResetPasswordByAdminAsync(workspace.CurrentUser.GetRequiredUserId(), SelectedUserId(), resetPassBox.Password);
                resetPassBox.Clear();
                Delta.Workspace.WorkspaceDialog.Show("Пароль пользователя успешно сброшен администратором.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ServiceException ex) { Delta.Workspace.WorkspaceDialog.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        resetRow.Children.Add(resetPassBox);
        resetRow.Children.Add(resetPassBtn);
        panel.Children.Add(resetRow);
        panel.Children.Add(new TextBlock { Text = "Создать нового пользователя (с назначением ролей)", FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 8) });
        var newLogin = new TextBox { Margin = new Thickness(0, 2, 0, 6), Padding = new Thickness(5) };
        var newPass = new PasswordBox { Margin = new Thickness(0, 2, 0, 6), Padding = new Thickness(5) };
        var newFio = new TextBox { Margin = new Thickness(0, 2, 0, 6), Padding = new Thickness(5) };
        var newEmail = new TextBox { Margin = new Thickness(0, 2, 0, 6), Padding = new Thickness(5) };
        var newRoles = new TextBox { Text = "Сотрудник", Margin = new Thickness(0, 2, 0, 10), Padding = new Thickness(5) };
        panel.Children.Add(new TextBlock { Text = "Логин:" }); panel.Children.Add(newLogin);
        panel.Children.Add(new TextBlock { Text = "Пароль (мин. 6 символов):" }); panel.Children.Add(newPass);
        panel.Children.Add(new TextBlock { Text = "ФИО:" }); panel.Children.Add(newFio);
        panel.Children.Add(new TextBlock { Text = "Email:" }); panel.Children.Add(newEmail);
        panel.Children.Add(new TextBlock { Text = "Роли через запятую (Администратор, Руководитель, Сотрудник):" }); panel.Children.Add(newRoles);
        var createBtn = new Button { Content = "Зарегистрировать пользователя", Padding = new Thickness(12, 7, 12, 7), HorizontalAlignment = HorizontalAlignment.Left };
        createBtn.Click += async (_, _) =>
        {
            try
            {
                workspace.CurrentUser.EnsureRole("Администратор");
                var req = new RegisterUserRequest
                {
                    Login = newLogin.Text,
                    Password = newPass.Password,
                    FullName = newFio.Text,
                    Email = newEmail.Text,
                    Roles = newRoles.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                };
                await workspace.Users.RegisterAsync(workspace.CurrentUser.GetRequiredUserId(), req);
                newLogin.Clear(); newPass.Clear(); newFio.Clear(); newEmail.Clear();
                ReloadUsers();
                Delta.Workspace.WorkspaceDialog.Show("Пользователь успешно создан.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ServiceException ex) { Delta.Workspace.WorkspaceDialog.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        panel.Children.Add(createBtn);

        panel.Children.Add(new TextBlock{Text="Связка профиля с Scrum-пользователем",FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,20,0,6)});
        panel.Children.Add(new TextBlock{Text="Профиль и Scrum имеют независимые ID. Сопоставление выполняется администратором вручную; совпадение ID само по себе права не переносит.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
        var identityChoices=scrumStore.ScrumIdentityChoices(workspace.CurrentUser.GetRequiredUserId());
        var identityPicker=new ComboBox{ItemsSource=identityChoices.DefaultView,DisplayMemberPath="full_name",SelectedValuePath="Id",SelectedValue=scrumStore.ActorId,MinWidth=360,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,8)};
        panel.Children.Add(identityPicker);
        var mapIdentity=new Button{Content="Сопоставить с выбранным Scrum-пользователем",Padding=new Thickness(12,7,12,7),HorizontalAlignment=HorizontalAlignment.Left};
        mapIdentity.Click+=(_,_)=>
        {
            try
            {
                workspace.CurrentUser.EnsureRole("Администратор");
                if(identityPicker.SelectedValue is not int target)throw new ServiceException("Выберите Scrum-пользователя.");
                if(Delta.Workspace.WorkspaceDialog.Show($"Связать профиль «{workspace.CurrentUser.FullName}» с Scrum ID {target}? Доступы Scrum будут соответствовать выбранной записи.","Подтвердите связку",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                scrumStore.MapAuthenticatedUser(workspace.CurrentUser.GetRequiredUserId(),target);onProfileChanged();
                Delta.Workspace.WorkspaceDialog.Show("Связка ID сохранена.","Готово",MessageBoxButton.OK,MessageBoxImage.Information);
            }
            catch(Exception ex){Delta.Workspace.WorkspaceDialog.Show(ex.Message,"Связка Scrum ID",MessageBoxButton.OK,MessageBoxImage.Warning);}
        };
        panel.Children.Add(mapIdentity);
        scroll.Content = panel;
        return scroll;
    }
    private sealed class UserRow
    {
        public int Id { get; set; }
        public string Login { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string StatusText { get; set; } = string.Empty;
        public string RolesText { get; set; } = string.Empty;
    }
}
