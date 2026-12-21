using System.Windows;
using System.Windows.Controls;
using Delta.Workspace.Data;
using Delta.Workspace.Models;

namespace Delta.Workspace.Views;

public partial class BacklogEditor : Window
{
    private readonly BacklogItem original;
    private readonly IBacklogStore store;
    public int? SavedId { get; private set; }

    public BacklogEditor(BacklogItem item, IBacklogStore store)
    {
        original = item;
        this.store = store;
        InitializeComponent();
        Title = Heading.Text = item.Id == 0 ? "Новый элемент бэклога" : $"Редактирование {item.Code}";
        string projectName = store.Projects.FirstOrDefault(p => p.Id == item.ProjectId)?.Name
                             ?? $"Проект #{item.ProjectId}";
        ProjectText.Text = $"Проект: {projectName}";
        TitleBox.Text = item.Title;
        DescriptionBox.Text = item.Description ?? "";
        CriteriaBox.Text = item.AcceptanceCriteria ?? "";

        TypeBox.ItemsSource = new EditorChoice[] {
            new("Story", "История"), new("Bug", "Ошибка"), new("Task", "Задача")
        };
        TypeBox.SelectedValue = item.ItemType;
        PriorityBox.ItemsSource = new EditorChoice[] {
            new("Low", "Низкий"), new("Medium", "Средний"), new("High", "Высокий")
        };
        PriorityBox.SelectedValue = item.Priority;
        StatusBox.ItemsSource = new EditorChoice[] {
            new("New", "Новый"), new("Ready", "Готов")
        }.Where(choice => BacklogRules.CanSetStatus(item.Status, choice.Code)).ToArray();
        StatusBox.SelectedValue = item.Status;
        PointsBox.Text = item.StoryPoints?.ToString() ?? "";
        OrderBox.Text = item.SortOrder.ToString();
        UpdateStatusHint();
        Loaded += (_, _) => TitleBox.Focus();
    }

    private void StatusChanged(object sender, SelectionChangedEventArgs e) => UpdateStatusHint();

    private void UpdateStatusHint()
    {
        // SelectionChanged может быть вызван при выполнении InitializeComponent.
        if (CriteriaLabel is null || PointsLabel is null || StatusHint is null || StatusBox is null)
            return;

        bool required = Equals(StatusBox.SelectedValue, "Ready");
        CriteriaLabel.Text = required ? "Критерии приёмки *" : "Критерии приёмки";
        PointsLabel.Text = required ? "Story Points *" : "Story Points";
        StatusHint.Text = required
            ? "Для Ready обязательны оценка и критерии приёмки для Story, Bug и Task."
            : "В статусе New оценка и критерии могут оставаться пустыми.";
    }

    private void SaveItem(object sender, RoutedEventArgs e)
    {
        var input = new BacklogEditorInput(
            TitleBox.Text, DescriptionBox.Text, CriteriaBox.Text,
            TypeBox.SelectedValue as string ?? "", PriorityBox.SelectedValue as string ?? "",
            StatusBox.SelectedValue as string ?? "", PointsBox.Text, OrderBox.Text);
        var (item, error) = input.Build(original);
        if (item is null)
        {
            ShowError(error ?? "Проверьте введённые данные.");
            return;
        }

        try
        {
            SavedId = store.Save(item);
            DialogResult = true;
        }
        catch (InvalidOperationException ex) { ShowError(ex.Message); }
    }

    private void ShowError(string text)
    {
        ErrorText.Text = text;
        ErrorPanel.Visibility = Visibility.Visible;
    }
}
