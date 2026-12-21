using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Top.Workspace.Core.Data;
using Top.Workspace.Core.Models;
using Top.Workspace.Core.Services;

namespace Top.Workspace.Wpf;

public partial class KanbanBoardView : UserControl
{
    private readonly DatabaseConnection _database;
    private readonly int _projectId;
    private readonly int _actorId;
    public KanbanBoardView(string databasePath,int projectId,int actorId) { _database=new DatabaseConnection(databasePath);_projectId=projectId;_actorId=actorId;InitializeComponent(); }
    private TaskService? _service;
    private bool _isPlanner;
    private IReadOnlyList<UserChoice> Users()
    {
        using var cmd=_database.Connection.CreateCommand();cmd.CommandText="SELECT Id,coalesce(full_name,login) FROM Users ORDER BY coalesce(full_name,login)";
        using var reader=cmd.ExecuteReader();var list=new List<UserChoice>();while(reader.Read())list.Add(new UserChoice(reader.GetInt32(0),reader.GetString(1)));return list;
    }
    private bool CanEdit(TaskView task)=>_isPlanner || task.ReporterId==_actorId || task.PrimaryAssigneeId==_actorId;
    private async Task RunSafe(Func<Task> action)
    {
        try{await action();}
        catch(Exception ex){Delta.Workspace.WorkspaceToast.Show($"Операция не выполнена: {ex.Message}",true);}
    }
    private (int Id, int Status, string Name, string Color)[] _columns = [];
    private List<TaskView> _tasks = [];

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try { _database.Open(); DatabaseInitializer.Initialize(_database); EnsureColumns(); _service = new TaskService(_database); using(var permission=_database.Connection.CreateCommand()){permission.CommandText="SELECT count(*) FROM ScrumProjects WHERE ProjectId=@p AND (ProductOwnerUserId=@u OR ScrumMasterUserId=@u)";permission.Parameters.AddWithValue("@p",_projectId);permission.Parameters.AddWithValue("@u",_actorId);_isPlanner=Convert.ToInt32(permission.ExecuteScalar())>0;} await ReloadAsync(); }
        catch (Exception ex) { Delta.Workspace.WorkspaceDialog.Show($"Не удалось открыть базу данных.\n{ex.Message}", "TOP Workspace", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void EnsureColumns()
    {
        using(var count=_database.Connection.CreateCommand())
        {
            count.CommandText="SELECT count(*) FROM board_columns WHERE project_id=@p";count.Parameters.AddWithValue("@p",_projectId);
            if(Convert.ToInt32(count.ExecuteScalar())==0)
            {
                foreach(var (status,name) in new[]{(1,"К выполнению"),(2,"В работе"),(3,"На проверке"),(4,"Готово")})
                {
                    using var add=_database.Connection.CreateCommand();add.CommandText="INSERT INTO board_columns(project_id,name,position,status_id) VALUES(@p,@name,@position,@status)";
                    add.Parameters.AddWithValue("@p",_projectId);add.Parameters.AddWithValue("@name",name);add.Parameters.AddWithValue("@position",status);add.Parameters.AddWithValue("@status",status);add.ExecuteNonQuery();
                }
            }
        }
        using var select=_database.Connection.CreateCommand();select.CommandText="SELECT id,status_id,name FROM board_columns WHERE project_id=@p ORDER BY position,id";select.Parameters.AddWithValue("@p",_projectId);
        using var reader=select.ExecuteReader();var list=new List<(int,int,string,string)>();
        while(reader.Read()){int status=reader.GetInt32(1);list.Add((reader.GetInt32(0),status,reader.GetString(2),status switch{2=>"#DDEBFF",3=>"#F2E5FF",4=>"#DDF4E8",_=>"#E7E9F1"}));}
        _columns=list.ToArray();
    }
    private async Task ReloadAsync()
    {
        if (_service is null) return;
        _tasks = await _service.GetAllTasksAsync(_projectId);
        var term = SearchBox.Text.Trim();
        var priority = (PriorityFilter?.SelectedItem as ComboBoxItem)?.Tag as string ?? "all";
        var assignee = AssigneeFilter?.Text.Trim() ?? "";
        var due = DueFilter?.SelectedDate?.ToString("yyyy-MM-dd");
        var shown = _tasks.Where(t => (term.Length == 0 || t.Title.Contains(term, StringComparison.OrdinalIgnoreCase) || (t.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)) && (priority == "all" || t.Priority == priority) && (assignee.Length == 0 || (t.PrimaryAssigneeLogin?.Contains(assignee, StringComparison.OrdinalIgnoreCase) ?? false)) && (due is null || string.CompareOrdinal(t.DueDate, due) <= 0)).ToList();
        TaskCount.Text = $"{shown.Count} задач";
        Board.Children.Clear();
        foreach (var column in _columns)
        {
            var tasks = shown.Where(t => t.BoardColumnId == column.Id || (t.BoardColumnId is null && t.StatusId == column.Status)).ToList();
            var panel = new StackPanel { Width = 278, Margin = new Thickness(8,0,8,0), Tag = column };
            panel.AllowDrop = true; panel.Drop += Column_Drop;
            var header = new Border { Background = Application.Current.Resources["Surface"] as Brush ?? Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(15,13,15,13), Margin = new Thickness(0,0,0,10) };
            var headerGrid = new Grid(); headerGrid.ColumnDefinitions.Add(new ColumnDefinition()); headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.Children.Add(new TextBlock { Text=column.Name, FontSize=14, FontWeight=FontWeights.SemiBold, Foreground=Application.Current.Resources["Ink"] as Brush ?? Brush("#263244"), VerticalAlignment=VerticalAlignment.Center });
            var count = new Border { Background=Brush(column.Color), CornerRadius=new CornerRadius(12), Padding=new Thickness(9,3,9,3), Child=new TextBlock { Text=tasks.Count.ToString(), FontSize=11, FontWeight=FontWeights.Bold, Foreground=Brush("#39465A") } }; Grid.SetColumn(count,1); headerGrid.Children.Add(count); header.Child=headerGrid; panel.Children.Add(header);
            foreach (var task in tasks) panel.Children.Add(CreateCard(task));
            if (tasks.Count == 0)
            {
                var empty = new TextBlock { Text="Перетащите задачу сюда", Foreground=Brush("#9AA3B1"), FontSize=12, HorizontalAlignment=HorizontalAlignment.Center, Margin=new Thickness(5,22,5,0), AllowDrop=true, Tag=column };
                empty.Drop += Column_Drop; panel.Children.Add(empty);
            }
            Board.Children.Add(panel);
        }
    }

    private Border CreateCard(TaskView task)
    {
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text=$"TOP-{task.Id}", FontSize=10, FontWeight=FontWeights.Bold, Foreground=Brush("#7779D9") });
        body.Children.Add(new TextBlock { Text=task.Title, FontSize=14, FontWeight=FontWeights.SemiBold, Foreground=Application.Current.Resources["Ink"] as Brush ?? Brush("#202B3A"), TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,6,0,5) });
        if (!string.IsNullOrWhiteSpace(task.Description)) body.Children.Add(new TextBlock { Text=task.Description, FontSize=12, Foreground=Application.Current.Resources["Muted"] as Brush ?? Brush("#748091"), TextWrapping=TextWrapping.Wrap, MaxHeight=54 });
        if(task.PrimaryAssigneeLogin is not null)
        {
            var initials=task.PrimaryAssigneeLogin.Trim();initials=initials.Length==0?"?":initials[..1].ToUpperInvariant();
            var assigned=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,4,0,0)};
            assigned.Children.Add(new Border{Width=25,Height=25,CornerRadius=new CornerRadius(13),Background=Application.Current.Resources["Accent"] as Brush??Brush("#6557D8"),Child=new TextBlock{Text=initials,Foreground=Brushes.White,FontSize=11,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});
            assigned.Children.Add(new TextBlock{Text=$"  {task.PrimaryAssigneeLogin}",FontSize=11,Foreground=Application.Current.Resources["Muted"] as Brush??Brush("#748091"),VerticalAlignment=VerticalAlignment.Center});body.Children.Add(assigned);
        }
        if(task.DueDate is not null)body.Children.Add(new TextBlock{Text=$"Срок: {task.DueDate}",FontSize=11,Foreground=Brush("#526178")});
        var foot = new StackPanel { Margin=new Thickness(0,10,0,0) };
        var priority = new TextBlock { Text=task.Priority switch { "high" => "ВЫСОКИЙ", "medium" => "СРЕДНИЙ", _ => "НИЗКИЙ" }, FontSize=10, FontWeight=FontWeights.Bold, Foreground=Brush(task.Priority=="high"?"#B42342":task.Priority=="medium"?"#9A5800":"#176A43"), VerticalAlignment=VerticalAlignment.Center };
        var actions = new WrapPanel { Margin=new Thickness(0,6,0,0) };
        var edit = new Button { IsEnabled=CanEdit(task), Content="Изменить", Padding=new Thickness(8,5,8,5), Margin=new Thickness(0,0,5,0), FontSize=11, Tag=task }; edit.Click += Edit_Click;
        var delete = new Button { IsEnabled=_isPlanner || task.ReporterId==_actorId, Content="В архив", Padding=new Thickness(8,5,8,5), FontSize=11, Background=Brush("#FCE9E9"), Foreground=Brush("#B34D53"), Tag=task }; delete.Click += Delete_Click;
        var move = new ComboBox { Width=220, ToolTip="Переместить в колонку", Margin=new Thickness(0,0,5,5), ItemsSource=_columns.Select(x=>new {x.Id,x.Name}).ToArray(), DisplayMemberPath="Name", SelectedValuePath="Id", SelectedValue=task.BoardColumnId ?? _columns.FirstOrDefault(x=>x.Status==task.StatusId).Id, IsEnabled=CanEdit(task), Tag=task };
        move.SelectionChanged += CardColumn_Changed;
        actions.Children.Add(move); actions.Children.Add(edit); actions.Children.Add(delete); foot.Children.Add(priority);foot.Children.Add(actions); body.Children.Add(foot);
        var card = new Border { Background=Application.Current.Resources["Surface"] as Brush ?? Brush("#FFFFFF"), CornerRadius=new CornerRadius(10), Padding=new Thickness(14), Margin=new Thickness(0,0,0,9), Child=body, Tag=task.Id, Cursor=Cursors.Hand };
        card.MouseMove += Card_MouseMove; return card;
    }

    private void Card_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && sender is Border { Tag:int id }) DragDrop.DoDragDrop((DependencyObject)sender, id, DragDropEffects.Move);
    }
    private async void Column_Drop(object sender, DragEventArgs e)
    {
        if (_service is null || !e.Data.GetDataPresent(typeof(int))) return;
        var moving=_tasks.FirstOrDefault(t=>t.Id==(int)e.Data.GetData(typeof(int))!);if(moving is null || !CanEdit(moving))return;
        var col = sender is FrameworkElement { Tag: ValueTuple<int,int,string,string> tuple } ? tuple : ((FrameworkElement)sender).Parent is FrameworkElement parent ? ((ValueTuple<int,int,string,string>)parent.Tag) : default;
        if(col==default)return;
        await RunSafe(async()=>{if(await _service.MoveTaskToColumnAsync(moving.Id,col.Item1,col.Item2,_actorId))await ReloadAsync();});
    }

    private async void CardColumn_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(_service is null || sender is not ComboBox {Tag:TaskView task,SelectedValue:int id} || id==(task.BoardColumnId??task.StatusId))return;
        var column=_columns.FirstOrDefault(x=>x.Id==id);
        if(column==default || !CanEdit(task))return;
        await RunSafe(async()=>{if(await _service.MoveTaskToColumnAsync(task.Id,column.Id,column.Status,_actorId))await ReloadAsync();});
    }
    private async void Add_Click(object sender,RoutedEventArgs e)
    {
        if(_service is null)return;
        var dialog=new TaskDialog(Users());if(dialog.ShowDialog()!=true)return;
        await RunSafe(async()=>{await _service.CreateTaskAsync(new TaskDto{ProjectId=_projectId,BoardColumnId=_columns[0].Id,StatusId=_columns[0].Status,ReporterId=_actorId,PrimaryAssigneeId=dialog.AssigneeId,Title=dialog.TaskTitle,Description=dialog.Description,Priority=dialog.Priority,DueDate=dialog.DueDate},_actorId);await ReloadAsync();Delta.Workspace.WorkspaceToast.Show("Задача создана.");});
    }
    private async void Edit_Click(object sender,RoutedEventArgs e)
    {
        if(_service is null || sender is not Button {Tag:TaskView task} || !CanEdit(task))return;
        var dialog=new TaskDialog(Users(),task);if(dialog.ShowDialog()!=true)return;
        await RunSafe(async()=>{await _service.UpdateTaskAsync(task.Id,new TaskDto{ProjectId=_projectId,BoardColumnId=task.BoardColumnId,StatusId=task.StatusId,ReporterId=task.ReporterId,PrimaryAssigneeId=dialog.AssigneeId,Title=dialog.TaskTitle,Description=dialog.Description,Priority=dialog.Priority,DueDate=dialog.DueDate},_actorId);await ReloadAsync();});
    }
    private async void Delete_Click(object sender,RoutedEventArgs e)
    {
        if(_service is null || sender is not Button {Tag:TaskView task} || !(_isPlanner || task.ReporterId==_actorId))return;
        if(Delta.Workspace.WorkspaceDialog.Show($"Архивировать задачу «{task.Title}»?","Архивирование",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        await RunSafe(async()=>{await _service.DeleteTaskAsync(task.Id,_actorId);await ReloadAsync();Delta.Workspace.WorkspaceToast.Show("Задача помещена в архив.");});
    }
    private async void Search_Changed(object sender, TextChangedEventArgs e) { if (IsLoaded && _service is not null) await RunSafe(ReloadAsync); }
    private async void Filter_Changed(object sender, SelectionChangedEventArgs e) { if (IsLoaded && _service is not null) await RunSafe(ReloadAsync); }
    private async void Due_Changed(object sender, SelectionChangedEventArgs e) { if (IsLoaded && _service is not null) await RunSafe(ReloadAsync); }
    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color));
    private void View_Unloaded(object sender, RoutedEventArgs e) { _service?.Dispose(); _database.Dispose(); }
}
