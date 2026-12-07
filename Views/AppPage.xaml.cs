using System.Windows.Controls;

namespace OneFlowHub.Views;

public partial class AppPage : UserControl
{
    public AppPage() => InitializeComponent();

    private void OnBack(object sender, System.Windows.RoutedEventArgs e)
    {
        if (System.Windows.Window.GetWindow(this)?.DataContext is OneFlowHub.ViewModels.MainVM vm) vm.Details = null;
    }
}
