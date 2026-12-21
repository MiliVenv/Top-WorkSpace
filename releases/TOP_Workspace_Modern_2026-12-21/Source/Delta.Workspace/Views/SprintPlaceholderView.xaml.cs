using System.Windows.Controls;
using Delta.Workspace.Models;

namespace Delta.Workspace.Views;

public partial class SprintPlaceholderView : UserControl
{
    public SprintPlaceholderView(ProjectOption project)
    {
        InitializeComponent();
        ProjectName.Text = project.Name;
        ProjectIdLabel.Text = $"ProjectId = {project.Id}";
    }
}
