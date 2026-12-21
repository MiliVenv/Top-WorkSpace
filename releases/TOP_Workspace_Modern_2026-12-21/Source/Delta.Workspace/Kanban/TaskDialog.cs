using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Top.Workspace.Core.Models;
namespace Top.Workspace.Wpf;
internal sealed record UserChoice(int Id,string Name);
internal sealed class TaskDialog : Window
{
    private readonly TextBox title=new(){MinHeight=38};
    private readonly TextBox description=new(){Height=105,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    private readonly ComboBox priority=new(){MinHeight=38,DisplayMemberPath="Name",SelectedValuePath="Code"};
    private readonly ComboBox assignee=new(){MinHeight=38,DisplayMemberPath="Name",SelectedValuePath="Id"};
    private readonly DatePicker due=new(){MinHeight=38};
    public string TaskTitle=>title.Text.Trim();
    public string? Description=>string.IsNullOrWhiteSpace(description.Text)?null:description.Text.Trim();
    public string Priority=>priority.SelectedValue as string ?? "medium";
    public int? AssigneeId=>assignee.SelectedValue is int id && id>0?id:null;
    public string? DueDate=>due.SelectedDate?.ToString("yyyy-MM-dd");
    public TaskDialog(IReadOnlyList<UserChoice> users,TaskView? task=null)
    {
        Title=task is null?"Новая задача":$"Задача TOP-{task.Id}";
        Width=500;Height=575;MinHeight=540;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Owner=Application.Current.MainWindow;
        Background=Brush("#F4F6FB");
        priority.ItemsSource=new[]{new {Code="low",Name="Низкий"},new {Code="medium",Name="Средний"},new {Code="high",Name="Высокий"}};
        assignee.ItemsSource=new[]{new UserChoice(0,"Не назначен")}.Concat(users).ToArray();
        if(task is not null){title.Text=task.Title;description.Text=task.Description??"";priority.SelectedValue=task.Priority;assignee.SelectedValue=task.PrimaryAssigneeId??0;if(DateTime.TryParse(task.DueDate,out var date))due.SelectedDate=date;}
        else{priority.SelectedValue="medium";assignee.SelectedValue=0;}
        var root=new StackPanel{Margin=new Thickness(25)};
        root.Children.Add(new TextBlock{Text=Title,FontSize=22,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,14)});
        root.Children.Add(Label("Название"));root.Children.Add(title);
        root.Children.Add(Label("Описание"));root.Children.Add(description);
        root.Children.Add(Label("Приоритет"));root.Children.Add(priority);
        root.Children.Add(Label("Исполнитель"));root.Children.Add(assignee);
        root.Children.Add(Label("Срок выполнения"));root.Children.Add(due);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
        var cancel=new Button{Content="Отмена",MinWidth=105,Margin=new Thickness(0,0,8,0)};cancel.Click+=(_,_)=>DialogResult=false;
        var save=new Button{Content="Сохранить",MinWidth=115,Background=Brush("#6557D8"),Foreground=Brushes.White};
        save.Click+=(_,_)=>{if(TaskTitle.Length==0){Delta.Workspace.WorkspaceDialog.Show(this,"Введите название задачи.","Проверка",MessageBoxButton.OK,MessageBoxImage.Warning);return;}DialogResult=true;};
        actions.Children.Add(cancel);actions.Children.Add(save);root.Children.Add(actions);
        Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    private static TextBlock Label(string text)=>new(){Text=text,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,10,0,4)};
    private static SolidColorBrush Brush(string color)=>new((Color)ColorConverter.ConvertFromString(color));
}
