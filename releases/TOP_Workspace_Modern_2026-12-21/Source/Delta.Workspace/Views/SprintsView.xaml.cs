using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Delta.Workspace.Data;
using Delta.Workspace.Models;
namespace Delta.Workspace.Views;
public partial class SprintsView : UserControl
{
    private readonly SqlBacklogStore db;
    private readonly ProjectOption project;
    private bool refreshing;
    public SprintsView(SqlBacklogStore db, ProjectOption project)
    {
        this.db=db; this.project=project; InitializeComponent();
        StartDate.SelectedDate=DateTime.Today; EndDate.SelectedDate=DateTime.Today.AddDays(7);
        Refresh();
    }
    private int SprintId => SprintPicker.SelectedValue is int id ? id : throw new InvalidOperationException("Выберите спринт.");
    private void Do(Action action)
    {
        try { action(); Error.Text="";Delta.Workspace.WorkspaceToast.Show("Изменения спринта сохранены."); }
        catch (Exception ex) { Error.Text=ex.Message;Delta.Workspace.WorkspaceToast.Show(ex.Message,true); }
    }
    private (DateTime Start,DateTime End) Dates()
    {
        if (StartDate.SelectedDate is not DateTime start || EndDate.SelectedDate is not DateTime end) throw new InvalidOperationException("Выберите даты начала и окончания.");
        if (end < start) throw new InvalidOperationException("Дата окончания должна быть не раньше начала.");
        return (start,end);
    }
    private void Create(object sender,RoutedEventArgs e)=>Do(()=>{var d=Dates();db.Action("Create",project.Id,name:NameBox.Text,goal:GoalBox.Text,start:d.Start,end:d.End);Refresh();});
    private void UpdateSprintClick(object sender,RoutedEventArgs e)=>Do(()=>{var d=Dates();db.UpdateSprint(project.Id,SprintId,NameBox.Text,GoalBox.Text,d.Start,d.End);Refresh();});
    private void Add(object sender,RoutedEventArgs e)=>Do(()=>
    {
        var ids=ItemPicker.SelectedItems.Cast<DataRowView>().Select(x=>Convert.ToInt32(x["Id"])).ToArray();
        if(ids.Length==0)throw new InvalidOperationException("Выберите элементы для добавления.");
        foreach(var id in ids)db.Action("Add",project.Id,SprintId,id);
        Refresh();
    });
    private void Start(object sender,RoutedEventArgs e)=>Do(()=>{db.Action("Start",project.Id,SprintId);Refresh();});
    private void Complete(object sender,RoutedEventArgs e)=>Do(()=>
    {
        if(Delta.Workspace.WorkspaceDialog.Show("Завершить спринт и перенести незавершённые задачи?","Подтверждение",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        db.Execute("EXEC dbo.usp_Hotel_CompleteAndCarryOver @CompletedSprintId=@s,@TargetSprintId=@target,@ActorUserId=@u",("@s",SprintId),("@target",TargetPicker.SelectedValue),("@u",db.ActorId));Refresh();
    });
    private void SelectedSprint(object sender,SelectionChangedEventArgs e)
    {
        if(!refreshing && Board is not null)Do(Render);
    }
    private void Refresh()
    {
        refreshing=true;
        var old=SprintPicker.SelectedValue;
        SprintPicker.ItemsSource=db.Read("SELECT Id,Name+' ['+Status+']' Name FROM dbo.Sprints WHERE ProjectId=@p ORDER BY Id DESC",("@p",project.Id)).DefaultView;
        SprintPicker.SelectedValue=old;
        if(SprintPicker.SelectedIndex<0)SprintPicker.SelectedIndex=0;
        TargetPicker.ItemsSource=db.Read("SELECT Id,Name FROM dbo.Sprints WHERE ProjectId=@p AND Status='Planned' ORDER BY StartDate,Id",("@p",project.Id)).DefaultView;
        ItemPicker.ItemsSource=db.Read("SELECT Id,Title FROM dbo.BacklogItems b WHERE ProjectId=@p AND Status='Ready' AND IsArchived=0 AND NOT EXISTS(SELECT 1 FROM dbo.SprintBacklogItems s WHERE s.BacklogItemId=b.Id AND s.IsCurrentPlacement=1)",("@p",project.Id)).DefaultView;
        refreshing=false; Render();
    }
    private void Render()
    {
        Board.Children.Clear();
        var completed=db.Read("SELECT s.Name,s.EndDate,ss.PlannedStoryPoints,ss.CompletedStoryPoints,ss.CarriedOverItemsCount FROM dbo.Sprints s LEFT JOIN dbo.SprintSummaries ss ON ss.SprintId=s.Id WHERE s.ProjectId=@p AND s.Status='Completed' ORDER BY s.EndDate DESC",("@p",project.Id));CompletedGrid.ItemsSource=completed.DefaultView;CompletedEmpty.Visibility=completed.Rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        if(SprintPicker.SelectedValue is not int id)
        {
            BoardEmpty.Visibility=Visibility.Visible;Summary.Text="Спринт не выбран";
            CreateButton.IsEnabled=db.CanManage(project.Id); UpdateButton.IsEnabled=AddButton.IsEnabled=StartButton.IsEnabled=CompleteButton.IsEnabled=false;
            BurndownGrid.ItemsSource=null;HistoryGrid.ItemsSource=null;HistoryEmpty.Visibility=Visibility.Visible;DrawChart(new DataTable(),null,null);return;
        }
        var info=db.Read("SELECT Name,Goal,StartDate,EndDate,Status,CreatedByUserId FROM Sprints WHERE Id=@s AND ProjectId=@p",("@s",id),("@p",project.Id));
        if(info.Rows.Count==0)return;
        var row=info.Rows[0];string state=(string)row["Status"];
        bool creator=(int)row["CreatedByUserId"]==db.ActorId;
        bool canPlan=creator && state=="Planned" && db.CanManage(project.Id);
        NameBox.Text=(string)row["Name"]; GoalBox.Text=row["Goal"] is DBNull?"":(string)row["Goal"];
        StartDate.SelectedDate=DateTime.TryParse(row["StartDate"].ToString(),out var start)?start:null;
        EndDate.SelectedDate=DateTime.TryParse(row["EndDate"].ToString(),out var end)?end:null;
        CreateButton.IsEnabled=db.CanManage(project.Id);UpdateButton.IsEnabled=AddButton.IsEnabled=StartButton.IsEnabled=canPlan;
        CompleteButton.IsEnabled=creator && state=="Active";
        var chart=db.Read("SELECT RecordDate,RemainingStoryPoints,CompletedStoryPoints,RemainingTasksCount FROM dbo.SprintDailyBurndown WHERE SprintId=@s ORDER BY RecordDate",("@s",id));
        BurndownGrid.ItemsSource=chart.DefaultView;DrawChart(chart,DateTime.TryParse(row["StartDate"].ToString(),out var sprintStart)?sprintStart.Date:null,DateTime.TryParse(row["EndDate"].ToString(),out var sprintEnd)?sprintEnd.Date:null);
        var history=db.Read("SELECT h.ChangedAt,h.FieldName,h.OldValue,h.NewValue,u.FullName FROM dbo.SprintItemHistory h JOIN dbo.Users u ON u.Id=h.ChangedByUserId WHERE h.SprintId=@s ORDER BY h.ChangedAt DESC",("@s",id));HistoryGrid.ItemsSource=history.DefaultView;HistoryEmpty.Visibility=history.Rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        var placements=db.Read("SELECT s.Id,b.Title,s.BoardStatus,s.StoryPointsAtPlanning,s.AssigneeUserId FROM dbo.SprintBacklogItems s JOIN dbo.BacklogItems b ON b.Id=s.BacklogItemId WHERE s.SprintId=@s AND (s.IsCurrentPlacement=1 OR (@done=1 AND EXISTS(SELECT 1 FROM SprintItemHistory h WHERE h.SprintBacklogItemId=s.Id AND h.FieldName='SprintClosed'))) ORDER BY s.SortOrder,s.Id",("@s",id),("@done",state=="Completed"?1:0));
        Summary.Text=$"Статус: {state switch {"Planned"=>"запланирован","Active"=>"активен","Completed"=>"завершён",_=>state}} · Задач: {placements.Rows.Count} · SP: {placements.Rows.Cast<DataRow>().Sum(r=>Convert.ToInt32(r["StoryPointsAtPlanning"]))}";
        BoardEmpty.Visibility=placements.Rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        foreach(var status in new[]{"не начат","в работе","на проверке","выполнен"})
        {
            var stack=new StackPanel{Margin=new Thickness(5)};
            Board.Children.Add(stack);
            stack.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(235,232,252)),CornerRadius=new CornerRadius(8),Padding=new Thickness(10),Child=new TextBlock{Text=status,FontWeight=FontWeights.SemiBold}});
            foreach(DataRow r in placements.Rows)
            {
                if((string)r["BoardStatus"]!=status)continue;
                int placementId=(int)r["Id"];
                var card=new StackPanel{Margin=new Thickness(0,6,0,0)};
                card.Children.Add(new TextBlock{Text=$"{r["Title"]} · {r["StoryPointsAtPlanning"]} SP",FontWeight=FontWeights.SemiBold});
                if(canPlan)
                {
                    var remove=new Button{Content="Исключить из плана"};
                    remove.Click+=(_,_)=>Do(()=>{db.Action("Remove",project.Id,id,placementId);Refresh();});
                    card.Children.Add(remove);
                }
                bool assignee=r["AssigneeUserId"] is int u && u==db.ActorId;
                if(state=="Active" && assignee)
                {
                    var choice=new ComboBox{ItemsSource=new[]{"не начат","в работе","на проверке","выполнен"},SelectedItem=status};
                    card.Children.Add(choice);
                    var change=new Button{Content="Сменить статус"};
                    change.Click+=(_,_)=>Do(()=>{db.Execute("EXEC dbo.usp_Hotel_UpdateSprintItem @SprintBacklogItemId=@id,@ChangedByUserId=@u,@NewBoardStatus=@st,@NewAssigneeUserId=@assignee",("@id",placementId),("@u",db.ActorId),("@st",choice.SelectedItem),("@assignee",db.ActorId));Render();});
                    card.Children.Add(change);
                }
                stack.Children.Add(new Border{Background=Application.Current.Resources["Surface"] as Brush??Brushes.White,BorderBrush=Application.Current.Resources["Line"] as Brush??Brushes.Gray,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(9),Margin=new Thickness(0,6,0,0),Child=card});
            }
        }
    }
    private void DrawChart(DataTable data,DateTime? start,DateTime? end)
    {
        BurndownCanvas.Children.Clear();ChartEmpty.Visibility=data.Rows.Count==0?Visibility.Visible:Visibility.Collapsed;if(data.Rows.Count==0)return;
        const double left=48,top=28,width=620,height=142;int total=Math.Max(1,data.Rows.Cast<DataRow>().Max(r=>Convert.ToInt32(r["RemainingStoryPoints"])+Convert.ToInt32(r["CompletedStoryPoints"])));
        DateTime first=start??DateTime.Parse(data.Rows[0]["RecordDate"].ToString()!).Date;DateTime last=end??DateTime.Parse(data.Rows[^1]["RecordDate"].ToString()!).Date;if(last<=first)last=first.AddDays(1);double days=(last-first).TotalDays;
        for(int tick=0;tick<=4;tick++){double y=top+height*tick/4;var grid=new Line{X1=left,Y1=y,X2=left+width,Y2=y,Stroke=new SolidColorBrush(Color.FromRgb(224,229,238)),StrokeThickness=1};BurndownCanvas.Children.Add(grid);AddChartLabel($"{Math.Round(total*(1-tick/4.0))}",4,y-9);}
        BurndownCanvas.Children.Add(new Line{X1=left,Y1=top,X2=left,Y2=top+height,Stroke=new SolidColorBrush(Color.FromRgb(117,129,148)),StrokeThickness=1});BurndownCanvas.Children.Add(new Line{X1=left,Y1=top+height,X2=left+width,Y2=top+height,Stroke=new SolidColorBrush(Color.FromRgb(117,129,148)),StrokeThickness=1});
        AddChartLabel("Осталось SP",left,5);AddChartLabel(first.ToString("dd.MM"),left,top+height+5);AddChartLabel(last.ToString("dd.MM"),left+width-38,top+height+5);
        var ideal=new Polyline{Stroke=new SolidColorBrush(Color.FromRgb(148,157,174)),StrokeThickness=2,StrokeDashArray=new DoubleCollection{5,4}};ideal.Points.Add(new Point(left,top));ideal.Points.Add(new Point(left+width,top+height));BurndownCanvas.Children.Add(ideal);AddChartLabel("План",left+width-38,top+6);
        var actual=new Polyline{Stroke=new SolidColorBrush(Color.FromRgb(101,87,216)),StrokeThickness=3};
        foreach(DataRow row in data.Rows){DateTime date=DateTime.Parse(row["RecordDate"].ToString()!).Date;double x=left+Math.Clamp((date-first).TotalDays/days,0,1)*width;double y=top+height*(1-Math.Clamp(Convert.ToDouble(row["RemainingStoryPoints"])/total,0,1));actual.Points.Add(new Point(x,y));var marker=new Ellipse{Width=8,Height=8,Fill=actual.Stroke,ToolTip=$"{date:dd.MM.yyyy}: {row["RemainingStoryPoints"]} SP"};Canvas.SetLeft(marker,x-4);Canvas.SetTop(marker,y-4);BurndownCanvas.Children.Add(marker);}
        BurndownCanvas.Children.Add(actual);AddChartLabel("Факт",left+8,top+height-24);
    }
    private void AddChartLabel(string text,double x,double y){var label=new TextBlock{Text=text,FontSize=11,Foreground=new SolidColorBrush(Color.FromRgb(82,97,120))};Canvas.SetLeft(label,x);Canvas.SetTop(label,y);BurndownCanvas.Children.Add(label);}
}
