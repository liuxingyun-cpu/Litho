using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Litho.Core.Motion;
using Prism.Commands;
using Prism.Mvvm;

namespace Litho.Simulator;

/// <summary>
/// 仿真软件 ViewModel：轴选择、运动命令、前馈调参，并把采样数据归一化到 0~1 供曲线控件拉伸显示。
/// 核心是“控制质量”可视化——实时观察跟随误差随前馈/速度/加速度的变化。
/// </summary>
public class SimulatorViewModel : BindableBase
{
    public record AxisOption(int Index, string Display);

    private readonly SimulatorCore _core;
    private readonly DispatcherTimer _timer;

    private int _selectedAxis;
    private double _targetPosition = 100.0;
    private double _velocity = 100.0;
    private double _acceleration = 500.0;
    private double _deceleration = 500.0;
    private double _jogVelocity = 20.0;
    private double _kffV;
    private double _kffA;

    private string _currentState = "Disabled";
    private double _currentPosition;
    private double _currentVelocity;
    private double _currentError;
    private double _maxError;
    private double _rmsError;

    public PointCollection CmdPoints { get; } = new();
    public PointCollection ActPoints { get; } = new();
    public PointCollection ErrorPoints { get; } = new();

    public IReadOnlyList<AxisOption> Axes { get; }

    public int SelectedAxis
    {
        get => _selectedAxis;
        set { if (SetProperty(ref _selectedAxis, value)) OnAxisChanged(); }
    }

    public double TargetPosition { get => _targetPosition; set => SetProperty(ref _targetPosition, value); }
    public double Velocity { get => _velocity; set => SetProperty(ref _velocity, value); }
    public double Acceleration { get => _acceleration; set => SetProperty(ref _acceleration, value); }
    public double Deceleration { get => _deceleration; set => SetProperty(ref _deceleration, value); }
    public double JogVelocity { get => _jogVelocity; set => SetProperty(ref _jogVelocity, value); }

    public double KffV { get => _kffV; set { if (SetProperty(ref _kffV, value)) ApplyFeedforward(); } }
    public double KffA { get => _kffA; set { if (SetProperty(ref _kffA, value)) ApplyFeedforward(); } }

    public string CurrentState { get => _currentState; private set => SetProperty(ref _currentState, value); }
    public double CurrentPosition { get => _currentPosition; private set => SetProperty(ref _currentPosition, value); }
    public double CurrentVelocity { get => _currentVelocity; private set => SetProperty(ref _currentVelocity, value); }
    public double CurrentError { get => _currentError; private set => SetProperty(ref _currentError, value); }
    public double MaxError { get => _maxError; private set => SetProperty(ref _maxError, value); }
    public double RmsError { get => _rmsError; private set => SetProperty(ref _rmsError, value); }

    public DelegateCommand EnableCommand { get; }
    public DelegateCommand DisableCommand { get; }
    public DelegateCommand HomeCommand { get; }
    public DelegateCommand MoveCommand { get; }
    public DelegateCommand JogPositiveCommand { get; }
    public DelegateCommand JogNegativeCommand { get; }
    public DelegateCommand StopCommand { get; }
    public DelegateCommand ClearChartCommand { get; }

    public SimulatorViewModel()
    {
        _core = new SimulatorCore(13);

        var config = EquipmentConfiguration.CreateDefault(13);
        Axes = config.Axes
            .Select(a => new AxisOption(a.Index, $"轴{a.Index + 1} · {a.Role}"))
            .ToList();

        EnableCommand = new DelegateCommand(() => _core.Enable(SelectedAxis));
        DisableCommand = new DelegateCommand(() => _core.Disable(SelectedAxis));
        HomeCommand = new DelegateCommand(() => _core.Home(SelectedAxis, Profile()));
        MoveCommand = new DelegateCommand(() => _core.MoveTo(SelectedAxis, TargetPosition, Profile()));
        JogPositiveCommand = new DelegateCommand(() => _core.MoveVelocity(SelectedAxis, Math.Abs(JogVelocity), JogProfile()));
        JogNegativeCommand = new DelegateCommand(() => _core.MoveVelocity(SelectedAxis, -Math.Abs(JogVelocity), JogProfile()));
        StopCommand = new DelegateCommand(() => _core.Stop(SelectedAxis, true));
        ClearChartCommand = new DelegateCommand(() => _core.SetObservedAxis(SelectedAxis));

        _core.Start();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    /// <summary>停止仿真循环与 UI 刷新（窗口关闭时调用）。</summary>
    public void Shutdown()
    {
        _timer.Stop();
        _core.Stop();
    }

    private MotionProfile Profile() => new()
    {
        Velocity = Math.Abs(Velocity),
        Acceleration = Math.Abs(Acceleration),
        Deceleration = Math.Abs(Deceleration),
    };

    private MotionProfile JogProfile() => new()
    {
        Velocity = Math.Abs(JogVelocity),
        Acceleration = Math.Abs(Acceleration),
        Deceleration = Math.Abs(Deceleration),
    };

    private void OnAxisChanged()
    {
        _core.SetObservedAxis(SelectedAxis);
        ApplyFeedforward();
    }

    private void ApplyFeedforward()
    {
        _core.SetFeedforward(SelectedAxis, new FeedforwardConfig
        {
            VelocityFeedforward = KffV,
            AccelerationFeedforward = KffA,
        });
    }

    private void Refresh()
    {
        CurrentState = _core.GetState(SelectedAxis).ToString();
        CurrentPosition = _core.GetActualPosition(SelectedAxis);
        CurrentVelocity = _core.GetVelocity(SelectedAxis);
        CurrentError = _core.GetFollowingError(SelectedAxis);

        var samples = _core.GetSamples();
        if (samples.Length >= 2)
            RebuildCharts(samples);
    }

    private void RebuildCharts(SimulatorCore.Sample[] samples)
    {
        double tMin = samples[0].Time;
        double tMax = samples[^1].Time;
        double window = Math.Max(tMax - tMin, 0.001);

        double posMin = Math.Min(samples.Min(s => s.CmdPos), samples.Min(s => s.ActPos));
        double posMax = Math.Max(samples.Max(s => s.CmdPos), samples.Max(s => s.ActPos));
        double posRange = Math.Max(posMax - posMin, 1e-6);

        double errAbsMax = samples.Max(s => Math.Abs(s.Error));
        double errRange = Math.Max(errAbsMax * 2.0, 1e-6);

        CmdPoints.Clear();
        ActPoints.Clear();
        ErrorPoints.Clear();

        foreach (var s in samples)
        {
            double x = (s.Time - tMin) / window;
            CmdPoints.Add(new Point(x, 1.0 - (s.CmdPos - posMin) / posRange));
            ActPoints.Add(new Point(x, 1.0 - (s.ActPos - posMin) / posRange));
            ErrorPoints.Add(new Point(x, 0.5 - s.Error / errRange));
        }

        MaxError = errAbsMax;
        RmsError = Math.Sqrt(samples.Average(s => s.Error * s.Error));
    }
}
