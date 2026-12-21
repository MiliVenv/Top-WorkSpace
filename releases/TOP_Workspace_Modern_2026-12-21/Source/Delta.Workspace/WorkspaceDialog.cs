using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Delta.Workspace;
public static class WorkspaceDialog
{
    public static MessageBoxResult Show(string text,string title,MessageBoxButton buttons,MessageBoxImage icon) => Show(Application.Current.MainWindow,text,title,buttons,icon);
    public static MessageBoxResult Show(Window? owner,string text,string title,MessageBoxButton buttons,MessageBoxImage icon)
    {
        var accent=icon switch {MessageBoxImage.Error=>"#B42342",MessageBoxImage.Warning=>"#B86A15",MessageBoxImage.Question=>"#6557D8",_=>"#176A43"};
        var window=new Window{Title=title,Width=480,MinHeight=220,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=owner is null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,Background=Brush("#F4F6FB")};
        if(owner is not null && owner!=window && owner.IsVisible)window.Owner=owner;
        MessageBoxResult result=MessageBoxResult.None;
        var panel=new StackPanel{Margin=new Thickness(25)};
        panel.Children.Add(new Border{Background=Brush(accent),Height=5,CornerRadius=new CornerRadius(3),Margin=new Thickness(0,0,0,18)});
        panel.Children.Add(new TextBlock{Text=title,FontSize=21,FontWeight=FontWeights.SemiBold,Foreground=Brush("#17243B"),Margin=new Thickness(0,0,0,12)});
        panel.Children.Add(new TextBlock{Text=text,FontSize=14,Foreground=Brush("#334155"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,24)});
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        Button MakeButton(string caption,MessageBoxResult value,bool primary)
        {
            var button=new Button{Content=caption,MinWidth=104,MinHeight=38,Margin=new Thickness(5,0,0,0),Foreground=primary?Brushes.White:Brush("#17243B"),Background=Brush(primary?"#6557D8":"#E9EDF5")};
            button.Click+=(_,_)=>{result=value;window.Close();};return button;
        }
        if(buttons==MessageBoxButton.YesNo || buttons==MessageBoxButton.YesNoCancel)
        {
            actions.Children.Add(MakeButton("Нет",MessageBoxResult.No,false));
            actions.Children.Add(MakeButton("Да",MessageBoxResult.Yes,true));
        }
        else if(buttons==MessageBoxButton.OKCancel)
        {
            actions.Children.Add(MakeButton("Отмена",MessageBoxResult.Cancel,false));
            actions.Children.Add(MakeButton("ОК",MessageBoxResult.OK,true));
        }
        else actions.Children.Add(MakeButton("Понятно",MessageBoxResult.OK,true));
        panel.Children.Add(actions);window.Content=panel;window.ShowDialog();return result;
    }
    private static SolidColorBrush Brush(string color)=>new((Color)ColorConverter.ConvertFromString(color));
}
