using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Delta.Workspace.Data;
using Delta.Workspace.Models;

namespace Delta.Workspace.Views;

public partial class BacklogView : UserControl
{
    private readonly IBacklogStore store;
    private readonly ProjectOption project;
    private IReadOnlyList<BacklogItem> projectItems = Array.Empty<BacklogItem>();

    public BacklogView(IBacklogStore store, ProjectOption project)
    {
        this.store = store;
        this.project = project;
        InitializeComponent();
        ProjectName.Text = project.Name;
        QuickPriorityBox.ItemsSource = new EditorChoice[] {
            new("Low", "Низкий"), new("Medium", "Средний"), new("High", "Высокий")
        };
        Refresh();
    }

    private void FilterChanged(object sender, TextChangedEventArgs e) => Refresh();
    private void StatusChanged(object sender, SelectionChangedEventArgs e) => Refresh();

    private void EstimateFilterChanged(object sender, RoutedEventArgs e) => Refresh();
    private void PriorityChanged(object sender, SelectionChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        // События XAML могут возникнуть до завершения InitializeComponent.
        if (ItemsGrid is null || SearchBox is null || StatusFilter is null ||
            PriorityFilter is null || NewItemButton is null || Summary is null || EmptyHint is null || EmptyTitle is null ||
            EmptyMessage is null || ResetFilterButton is null) return;

        int? selectedId = (ItemsGrid.SelectedItem as BacklogItem)?.Id;
        string filter = (StatusFilter.SelectedItem as ComboBoxItem)?.Tag as string ?? "All";
        NewItemButton.IsEnabled = store.CanManage(project.Id);
        projectItems = store.List(project.Id).Where(x => x.ProjectId == project.Id).ToArray();
        var result = BacklogListQuery.Apply(projectItems, project.Id, SearchBox.Text, filter, OnlyUnestimated?.IsChecked == true, (PriorityFilter.SelectedItem as ComboBoxItem)?.Tag as string);
        ResetFilterButton.IsEnabled = FiltersActive;

        ItemsGrid.ItemsSource = result.Items;
        var (estimated, total) = BacklogOrdering.EstimateSummary(projectItems);
        Summary.Text = $"Показано: {result.Items.Count} из {result.ProjectItemCount}";
        ProjectName.Text = $"{project.Name} — всего {total} SP, оценено {estimated} из {result.ProjectItemCount}";
        EmptyHint.Visibility = result.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (result.IsProjectEmpty)
        {
            EmptyTitle.Text = "Бэклог проекта пуст";
            EmptyMessage.Text = "В выбранном проекте пока нет элементов.";
        }
        else if (result.HasNoMatches)
        {
            EmptyTitle.Text = "Ничего не найдено";
            EmptyMessage.Text = "Измените запрос или сбросьте фильтры.";
        }
        else
        {
        }

        ItemsGrid.SelectedItem = result.Items.FirstOrDefault(x => x.Id == selectedId)
                                 ?? result.Items.FirstOrDefault();
        ShowDetails(ItemsGrid.SelectedItem as BacklogItem);
        UpdatePlanningControls(ItemsGrid.SelectedItem as BacklogItem);
    }

    private void ResetFilters(object sender, RoutedEventArgs e)
    {
        OnlyUnestimated.IsChecked = false;
        SearchBox.Clear();
        StatusFilter.SelectedIndex = 0;
        PriorityFilter.SelectedIndex = 0;
        Refresh();
    }

    private void ItemSelected(object sender, SelectionChangedEventArgs e)
    {
        var selected = ItemsGrid?.SelectedItem as BacklogItem;
        ShowDetails(selected);
        UpdatePlanningControls(selected);
    }

    private bool FiltersActive =>
        OnlyUnestimated?.IsChecked == true ||
        !string.IsNullOrWhiteSpace(SearchBox?.Text) ||
        ((StatusFilter?.SelectedItem as ComboBoxItem)?.Tag as string ?? "All") != "All" ||
        ((PriorityFilter?.SelectedItem as ComboBoxItem)?.Tag as string ?? "All") != "All";

    private void UpdatePlanningControls(BacklogItem? item)
    {
        if (QuickPointsBox is null || QuickPriorityBox is null || ApplyPlanningButton is null ||
            MoveUpButton is null || MoveDownButton is null || PrioritizeButton is null || PlanningHint is null)
            return;

        bool editable = store.CanManage(project.Id) && item is not null && BacklogRules.CanEdit(item);
        QuickPointsBox.Text = item?.StoryPoints?.ToString() ?? "";
        QuickPriorityBox.SelectedValue = item?.Priority;
        QuickPointsBox.IsEnabled = editable;
        QuickPriorityBox.IsEnabled = editable;
        ApplyPlanningButton.IsEnabled = editable;

        bool fullList = !FiltersActive;
        MoveUpButton.IsEnabled = fullList && editable && BacklogOrdering.CanMove(projectItems, item!.Id, -1);
        MoveDownButton.IsEnabled = fullList && editable && BacklogOrdering.CanMove(projectItems, item!.Id, 1);
        PrioritizeButton.IsEnabled = store.CanManage(project.Id) && fullList && projectItems.Count(BacklogRules.CanEdit) > 1;
        PlanningHint.Text = !fullList
            ? "Для перемещения и сортировки сбросьте поиск и фильтр статуса."
            : "Оценка и порядок доступны для новых и готовых элементов. Элементы спринта и выполненные сохраняют порядок.";
    }

    private void ApplyPlanning(object sender, RoutedEventArgs e)
    {
        if (ItemsGrid.SelectedItem is not BacklogItem item || !BacklogRules.CanEdit(item)) return;
        if (!BacklogOrdering.TryParsePoints(QuickPointsBox.Text, out int? points))
        {
            Delta.Workspace.WorkspaceDialog.Show("Story Points: введите целое число не меньше нуля.", "Проверка данных",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        ExecutePlanning(() =>
        {
            store.UpdatePlanning(project.Id, item.Id, points, QuickPriorityBox.SelectedValue as string ?? "");
            return $"{item.Code}: оценка и приоритет сохранены.";
        });
    }

    private void MoveUp(object sender, RoutedEventArgs e) => MoveSelected(-1);
    private void MoveDown(object sender, RoutedEventArgs e) => MoveSelected(1);

    private void MoveSelected(int direction)
    {
        if (FiltersActive || ItemsGrid.SelectedItem is not BacklogItem item || !BacklogRules.CanEdit(item)) return;
        ExecutePlanning(() => store.Move(project.Id, item.Id, direction)
            ? $"{item.Code}: позиция изменена." : "Дальнейшее перемещение невозможно.");
    }

    private void Prioritize(object sender, RoutedEventArgs e)
    {
        if (FiltersActive) return;
        ExecutePlanning(() => store.Prioritize(project.Id)
            ? "Новые и готовые элементы упорядочены по приоритету." : "Элементы уже упорядочены по приоритету.");
    }

    private void ExecutePlanning(Func<string> action)
    {
        try
        {
            string message = action();
            Refresh();
            if (ItemsGrid.SelectedItem is BacklogItem selected)
                ItemsGrid.ScrollIntoView(selected);
            SaveFeedback.Text = message;
            SaveFeedback.Visibility = Visibility.Visible;
            Delta.Workspace.WorkspaceToast.Show(message);
        }
        catch (InvalidOperationException ex)
        {
            Delta.Workspace.WorkspaceToast.Show(ex.Message,true);
        }
    }

    private void ShowDetails(BacklogItem? item)
    {
        if (DetailTitle is null || DetailDescription is null || DetailCriteria is null ||
            DetailMeta is null || EditButton is null) return;

        DetailTitle.Text = item is null ? "Нет выбранного элемента" : $"{item.Code} — {item.Title}";
        DetailDescription.Text = item is null ? "" : $"Описание: {item.Description ?? "не заполнено"}";
        DetailCriteria.Text = item is null ? "" : $"Критерии: {item.AcceptanceCriteria ?? "не заполнены"}";
        DetailMeta.Text = item is null ? "" :
            $"Тип: {item.TypeText}  |  Приоритет: {item.PriorityText}  |  SP: {item.PointsText}  |  Статус: {item.StatusText}";
        EditButton.IsEnabled = store.CanManage(project.Id) && item is not null && BacklogRules.CanEdit(item);
        ArchiveButton.IsEnabled = EditButton.IsEnabled;
        EditButton.ToolTip = item is not null && !BacklogRules.CanEdit(item)
            ? "Изменение элемента выполняется через модуль спринтов." : null;
    }

    private void AddItem(object sender, RoutedEventArgs e)
    {
        if (!store.CanManage(project.Id)) return;
        int order = store.List(project.Id).Select(x => x.SortOrder).DefaultIfEmpty(0).Max() + 1;
        var draft = new BacklogItem(0, project.Id, null, "", null, null, "Story", "Medium",
            null, "New", order, 1, DateTime.UtcNow);
        OpenEditor(draft);
    }

    private void EditItem(object sender, RoutedEventArgs e) => EditSelected();
    private void ArchiveItem(object sender, RoutedEventArgs e)
    {
        if (!store.CanManage(project.Id) || ItemsGrid.SelectedItem is not BacklogItem item || !BacklogRules.CanEdit(item)) return;
        if (Delta.Workspace.WorkspaceDialog.Show($"Поместить «{item.Title}» в архив?", "Архивирование", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        ExecutePlanning(() => { store.Archive(project.Id, item.Id); return $"{item.Code}: элемент помещён в архив."; });
    }
    private void EditOnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(ItemsGrid, source) is DataGridRow row &&
            row.Item is BacklogItem item && store.CanManage(project.Id) && BacklogRules.CanEdit(item))
            OpenEditor(item);
    }
    private void EditSelected()
    {
        if (store.CanManage(project.Id) && ItemsGrid.SelectedItem is BacklogItem item && BacklogRules.CanEdit(item))
            OpenEditor(item);
    }

    private void OpenEditor(BacklogItem item)
    {
        var editor = new BacklogEditor(item, store) { Owner = Window.GetWindow(this) };
        if (editor.ShowDialog() == true)
        {
            OnlyUnestimated.IsChecked = false;
            SearchBox.Clear();
            StatusFilter.SelectedIndex = 0;
            PriorityFilter.SelectedIndex = 0;
            Refresh();
            var saved = ItemsGrid.Items.OfType<BacklogItem>().FirstOrDefault(x => x.Id == editor.SavedId);
            if (saved is not null)
            {
                ItemsGrid.SelectedItem = saved;
                ItemsGrid.ScrollIntoView(saved);
                SaveFeedback.Text = $"{saved.Code}: {(item.Id == 0 ? "элемент создан" : "изменения сохранены")}.";
                SaveFeedback.Visibility = Visibility.Visible;
                Delta.Workspace.WorkspaceToast.Show(SaveFeedback.Text);
            }
        }
    }
}
