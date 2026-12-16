using Litho.Core.Events;
using Litho.Core.Motion;
using Prism.Commands;
using Prism.Events;
using Prism.Mvvm;

namespace Litho.Modules.Motion.ViewModels;

/// <summary>单个轴的面板项：展示位置/速度/跟随误差，提供使能/回零/Jog/定位/前馈操作。</summary>
public class AxisItemViewModel : BindableBase
{
    private readonly IMotionController _controller;
    private readonly int _index;

    private string _name = string.Empty;
    private string _role = string.Empty;
    private string _state = string.Empty;
    private double _commandPosition;
    private double _actualPosition;
    private double _velocity;
    private double _followingError;
    private double _targetPosition;
    private double _kffV = 0.9;
    private double _kffA = 0.4;

    public string Name { get => _name; private set => SetProperty(ref _name, value); }
    public string Role { get => _role; private set => SetProperty(ref _role, value); }
    public string State { get => _state; private set => SetProperty(ref _state, value); }
    public double CommandPosition { get => _commandPosition; private set => SetProperty(ref _commandPosition, value); }
    public double ActualPosition { get => _actualPosition; private set => SetProperty(ref _actualPosition, value); }
    public double Velocity { get => _velocity; private set => SetProperty(ref _velocity, value); }
    public double FollowingError { get => _followingError; private set => SetProperty(ref _followingError, value); }

    public double TargetPosition { get => _targetPosition; set => SetProperty(ref _targetPosition, value); }

    public double KffV
    {
        get => _kffV;
        set { if (SetProperty(ref _kffV, value)) ApplyFeedforward(); }
    }

    public double KffA
    {
        get => _kffA;
        set { if (SetProperty(ref _kffA, value)) ApplyFeedforward(); }
    }

    public DelegateCommand EnableCommand { get; }
    public DelegateCommand DisableCommand { get; }
    public DelegateCommand HomeCommand { get; }
    public DelegateCommand JogPositiveCommand { get; }
    public DelegateCommand JogNegativeCommand { get; }
    public DelegateCommand MoveCommand { get; }
    public DelegateCommand StopCommand { get; }

    public AxisItemViewModel(IMotionController controller, IEventAggregator events, AxisConfiguration config)
    {
        _controller = controller;
        _index = config.Index;
        Name = config.Name;
        Role = config.Role.ToString();
        State = controller.GetAxisState(_index).ToString();

        EnableCommand = new DelegateCommand(() => _controller.EnableAxis(_index));
        DisableCommand = new DelegateCommand(() => _controller.DisableAxis(_index));
        HomeCommand = new DelegateCommand(() => _controller.HomeAxis(_index));
        JogPositiveCommand = new DelegateCommand(() => _controller.Jog(_index, 20.0, true));
        JogNegativeCommand = new DelegateCommand(() => _controller.Jog(_index, 20.0, false));
        MoveCommand = new DelegateCommand(MoveToTarget);
        StopCommand = new DelegateCommand(() => _controller.Stop(_index, true));

        events.GetEvent<AxisPositionChangedEvent>().Subscribe(
            OnPositionChanged, ThreadOption.UIThread, false, p => p.Axis == _index);
        events.GetEvent<AxisStateChangedEvent>().Subscribe(
            OnStateChanged, ThreadOption.UIThread, false, p => p.Axis == _index);

        ApplyFeedforward();
    }

    private void MoveToTarget()
    {
        var profile = new MotionProfile
        {
            Velocity = 100.0,
            Acceleration = 500.0,
            Deceleration = 500.0,
        };
        _controller.MoveAbsolute(_index, TargetPosition, profile);
    }

    private void ApplyFeedforward() =>
        _controller.SetFeedforward(_index, new FeedforwardConfig
        {
            VelocityFeedforward = KffV,
            AccelerationFeedforward = KffA,
        });

    private void OnPositionChanged(AxisPositionChangedEvent.Payload p)
    {
        CommandPosition = p.CommandPosition;
        ActualPosition = p.ActualPosition;
        Velocity = p.Velocity;
        FollowingError = p.FollowingError;
    }

    private void OnStateChanged(AxisStateChangedEvent.Payload p) => State = p.State.ToString();
}
