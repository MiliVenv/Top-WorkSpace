using System.Windows;
using System.Windows.Controls;
using Delta.Workspace.Data;

namespace Delta.Workspace.Views;

internal sealed class NotificationCenterWindow : Window
{
    public NotificationCenterWindow(SqlBacklogStore store,int projectId)
    {
        Title="Центр уведомлений";Width=760;Height=520;MinWidth=560;MinHeight=360;WindowStartupLocation=WindowStartupLocation.CenterOwner;Owner=Application.Current.MainWindow;
        var root=new DockPanel{Margin=new Thickness(22)};
        var heading=new TextBlock{Text="События за 7 дней и ближайшие сроки",FontSize=22,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,14)};DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        var grid=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,ItemsSource=store.Read("SELECT Kind,OccurredAt,Message FROM (SELECT 'Изменение' AS Kind,h.changed_at AS OccurredAt,coalesce(u.full_name,u.login,'Участник')||': '||h.field_name||' — '||coalesce(h.new_value,'') AS Message FROM task_history h JOIN tasks t ON t.id=h.task_id LEFT JOIN users u ON u.id=h.changed_by WHERE t.project_id=@p AND date(h.changed_at)>=date('now','-7 day') UNION ALL SELECT 'Срок' AS Kind,t.due_date AS OccurredAt,'Задача «'||t.title||'» — приближается срок' AS Message FROM tasks t WHERE t.project_id=@p AND t.is_archived=0 AND t.due_date BETWEEN date('now') AND date('now','+7 day')) ORDER BY OccurredAt DESC LIMIT 80",("@p",projectId)).DefaultView};
        grid.Columns.Add(new DataGridTextColumn{Header="Тип",Binding=new System.Windows.Data.Binding("Kind"),Width=95});grid.Columns.Add(new DataGridTextColumn{Header="Когда",Binding=new System.Windows.Data.Binding("OccurredAt"),Width=145});grid.Columns.Add(new DataGridTextColumn{Header="Событие",Binding=new System.Windows.Data.Binding("Message"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});root.Children.Add(grid);
        Content=root;
    }
}
