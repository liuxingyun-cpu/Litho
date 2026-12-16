using System.Collections.ObjectModel;
using Litho.Core.Motion;
using Prism.Commands;
using Prism.Events;
using Prism.Mvvm;

namespace Litho.Modules.Motion.ViewModels;

public class MotionViewModel : BindableBase
{
    private readonly IMotionController _controller;
    private string _statusText = "未初始化";

    public ObservableCollection<AxisItemViewModel> Axes { get; } = new();

    public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }

    public DelegateCommand InitializeCommand { get; }
    public DelegateCommand EnableAllCommand { get; }
    public DelegateCommand DisableAllCommand { get; }
    public DelegateCommand StopAllCommand { get; }

    public MotionViewModel(IMotionController controller, EquipmentConfiguration config, IEventAggregator events)
    {
        _controller = controller;

        foreach (var a in config.Axes)
            Axes.Add(new AxisItemViewModel(controller, events, a));

        InitializeCommand = new DelegateCommand(Initialize);
        EnableAllCommand = new DelegateCommand(() =>
        {
            for (int i = 0; i < _controller.AxisCount; i++) _controller.EnableAxis(i);
        });
        DisableAllCommand = new DelegateCommand(() =>
        {
            for (int i = 0; i < _controller.AxisCount; i++) _controller.DisableAxis(i);
        });
        StopAllCommand = new DelegateCommand(_controller.StopAll);
    }

    private void Initialize()
    {
        _controller.Initialize();
        StatusText = $"已初始化 · {_controller.AxisCount} 轴（仿真模式）";
    }
}
