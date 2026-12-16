using System.Diagnostics;
using Litho.Core.Motion;
using Litho.Infrastructure.Motion;

namespace Litho.Simulator;

/// <summary>
/// 仿真核心：复用 <see cref="VirtualAxis"/> 的动力学模型（梯形规划 + 简化伺服环 + 前馈），
/// 后台周期推进所有轴，并对“观测轴”按固定间隔采样，供 UI 绘制实时曲线。
/// </summary>
public class SimulatorCore
{
    public readonly record struct Sample(double Time, double CmdPos, double ActPos, double Vel, double Error);

    private readonly VirtualAxis[] _axes;
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    private readonly Queue<Sample> _samples = new();
    private const int MaxSamples = 1200;
    private double _sampleAccumMs;
    private int _observedAxis;

    public int AxisCount => _axes.Length;

    public SimulatorCore(int axisCount)
    {
        _axes = new VirtualAxis[axisCount];
        for (int i = 0; i < axisCount; i++)
            _axes[i] = new VirtualAxis(i, $"Axis{i + 1}");
    }

    public void Start()
    {
        if (_loopTask is not null) return;
        _cts = new CancellationTokenSource();
        _loopTask = Task.Run(() => RunLoop(_cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _loopTask?.Wait(1000); } catch { /* 忽略 */ }
        _loopTask = null;
        _cts = null;
    }

    private void RunLoop(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        double lastMs = 0;
        const double dtMs = 1.0;     // 动力学步长 ~1ms
        const double sampleMs = 10.0; // 采样间隔 ~10ms

        while (!ct.IsCancellationRequested)
        {
            double nowMs = sw.Elapsed.TotalMilliseconds;
            double dt = Math.Min((nowMs - lastMs) / 1000.0, 0.02);
            lastMs = nowMs;

            lock (_gate)
            {
                foreach (var a in _axes)
                    a.Update(dt);

                _sampleAccumMs += dt * 1000.0;
                if (_sampleAccumMs >= sampleMs)
                {
                    _sampleAccumMs = 0;
                    var ax = _axes[_observedAxis];
                    _samples.Enqueue(new Sample(
                        nowMs / 1000.0, ax.CommandPosition, ax.ActualPosition, ax.CommandVelocity, ax.FollowingError));
                    while (_samples.Count > MaxSamples) _samples.Dequeue();
                }
            }

            try { Task.Delay(TimeSpan.FromMilliseconds(dtMs), ct).Wait(); }
            catch { break; }
        }
    }

    public void SetObservedAxis(int axis)
    {
        lock (_gate)
        {
            _observedAxis = Math.Clamp(axis, 0, _axes.Length - 1);
            _samples.Clear();
            _sampleAccumMs = 0;
        }
    }

    public Sample[] GetSamples()
    {
        lock (_gate) return _samples.ToArray();
    }

    // ---- 命令 ----

    public void Enable(int axis) { lock (_gate) _axes[axis].Enable(); }
    public void Disable(int axis) { lock (_gate) _axes[axis].Disable(); }
    public void Home(int axis, MotionProfile p) { lock (_gate) _axes[axis].Home(p); }
    public void MoveTo(int axis, double target, MotionProfile p) { lock (_gate) _axes[axis].MoveTo(target, p); }
    public void MoveVelocity(int axis, double velocity, MotionProfile p) { lock (_gate) _axes[axis].MoveVelocity(velocity, p); }
    public void Stop(int axis, bool decel) { lock (_gate) _axes[axis].Stop(decel); }
    public void SetFeedforward(int axis, FeedforwardConfig ff) { lock (_gate) _axes[axis].SetFeedforward(ff); }

    // ---- 读取 ----

    public AxisState GetState(int axis) { lock (_gate) return _axes[axis].State; }
    public double GetCommandPosition(int axis) { lock (_gate) return _axes[axis].CommandPosition; }
    public double GetActualPosition(int axis) { lock (_gate) return _axes[axis].ActualPosition; }
    public double GetVelocity(int axis) { lock (_gate) return _axes[axis].CommandVelocity; }
    public double GetFollowingError(int axis) { lock (_gate) return _axes[axis].FollowingError; }
}
