using System.Windows;

namespace Litho.Simulator;

public partial class MainWindow : Window
{
    private readonly SimulatorViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new SimulatorViewModel();
        DataContext = _vm;
    }

    protected override void OnClosed(EventArgs e)
    {
        _vm.Shutdown();
        base.OnClosed(e);
    }
}
