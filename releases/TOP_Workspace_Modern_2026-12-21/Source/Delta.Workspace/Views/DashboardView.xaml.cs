using System.Data;
using System.Windows;
using System.Windows.Controls;
using Delta.Workspace.Data;
using Delta.Workspace.Models;

namespace Delta.Workspace.Views;

public partial class DashboardView : UserControl
{
    public DashboardView(SqlBacklogStore store, ProjectOption project)
    {
        InitializeComponent();ProjectLabel.Text=project.Name;
        var items=store.List(project.Id);int total=items.Count,done=items.Count(x=>x.Status=="Done"),unestimated=items.Count(x=>x.StoryPoints is null);
        TotalCount.Text=total.ToString();DoneCount.Text=done.ToString();UnestimatedCount.Text=unestimated.ToString();
        var active=store.Read("SELECT count(*) FROM Sprints WHERE ProjectId=@p AND Status='Active'",("@p",project.Id));
        SprintCount.Text=active.Rows.Count==0?"0":Convert.ToString(active.Rows[0][0])??"0";
        int percent=total==0?0:(int)Math.Round(done*100.0/total);Progress.Value=percent;ProgressLabel.Text=$"{done} из {total} элементов завершено · {percent}%";
        try
        {
            var deadlines=store.Read("SELECT t.title AS Title,t.due_date AS DueDate,coalesce(u.full_name,u.login,'—') AS Assignee,CASE t.priority WHEN 'high' THEN 'Высокий' WHEN 'low' THEN 'Низкий' ELSE 'Средний' END AS Priority FROM tasks t LEFT JOIN users u ON u.id=t.primary_assignee_id WHERE t.project_id=@p AND t.is_archived=0 AND t.due_date IS NOT NULL AND t.due_date>=date('now') ORDER BY t.due_date LIMIT 8",("@p",project.Id));
            Deadlines.ItemsSource=deadlines.DefaultView;DeadlineEmpty.Visibility=deadlines.Rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        }
        catch { Deadlines.ItemsSource=null;DeadlineEmpty.Text="Сроки задач не найдены."; }
    }
}
