using System.Diagnostics;
using Litho.Core.Events;
using Litho.Core.Motion;
using Prism.Events;

namespace Litho.Infrastructure.Motion;

/// <summary>
/// 进程内仿真运动控制器：用若干 <see cref="VirtualAxis"/> 模拟运动，
/// 通过后台周期任务推进动力学，并把位置/状态经 Prism EventAggregator 广播。
/// 与真实雷赛卡（LeadshineMotionController）实现同一接口，可无缝切换。
/// </summary>
public class SimulatedMotionController : IMotionController
{
    private readonly IEventAggregator _events;
    private readonly VirtualAxis[] _axes;
    private readonly object _gate = new();

    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private AxisState[]? _prevStates;

    public int AxisCount => _axes.Length;

    public bool IsInitialized => _loopTask is not null;

    public SimulatedMotionController(IEventAggregator events, EquipmentConfiguration config)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
        var cfg = config ?? throw new ArgumentNullException(nameof(config));
        _axes = new VirtualAxis[cfg.AxisCount];
        for (int i = 0; i < cfg.AxisCount; i++)
            _axes[i] = new VirtualAxis(i, cfg.Axes[i].Name);
    }

    public void Initialize()
    {
        if (_loopTask is not null) return;

        _prevStates = new AxisState[_axes.Length];
        for (int i = 0; i < _axes.Length; i++) _prevStates[i] = _axes[i].State;

        _cts = new CancellationTokenSource();
        _loopTask = Task.Run(() => RunLoopAsync(_cts.Token));
    }

    public void Shutdown()
    {
        _cts?.Cancel();
        try { _loopTask?.Wait(1000); } catch { /* 忽略取消/超时 */ }
        _loopTask = null;
        _cts = null;
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        double last = 0;
        double lastPublish = 0;
        const double periodMs = 2.0;    // 仿真周期 ~500Hz
        const double publishMs = 10.0;  // UI 广播节流 ~100Hz

        while (!ct.IsCancellationRequested)
        {
            double now = sw.Elapsed.TotalMilliseconds;
            double dt = Math.Min((now - last) / 1000.0, 0.05);
            last = now;

            var changes = new List<AxisStateChangedEvent.Payload>();
            lock (_gate)
            {
                for (int i = 0; i < _axes.Length; i++)
                    _axes[i].Update(dt);
                CollectStateChanges(changes);
            }
            foreach (var c in changes)
                _events.GetEvent<AxisStateChangedEvent>().Publish(c);

            if (now - lastPublish >= publishMs)
            {
                lastPublish = now;
                PublishPositions();
            }

            try { await Task.Delay(TimeSpan.FromMilliseconds(periodMs), ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private void CollectStateChanges(List<AxisStateChangedEvent.Payload> changes)
    {
        if (_prevStates is null) return;
        for (int i = 0; i < _axes.Length; i++)
        {
            if (_axes[i].State != _prevStates[i])
            {
                _prevStates[i] = _axes[i].State;
                changes.Add(new AxisStateChangedEvent.Payload(i, _axes[i].State));
            }
        }
    }

    private void PublishPositions()
    {
        var payloads = new AxisPositionChangedEvent.Payload[_axes.Length];
        lock (_gate)
        {
            for (int i = 0; i < _axes.Length; i++)
            {
                var a = _axes[i];
                payloads[i] = new AxisPositionChangedEvent.Payload(
                    i, a.CommandPosition, a.ActualPosition, a.CommandVelocity, a.FollowingError);
            }
        }
        foreach (var p in payloads)
            _events.GetEvent<AxisPositionChangedEvent>().Publish(p);
    }

    // ---- 指令 ----

    public void EnableAxis(int axis)
    {
        lock (_gate) _axes[axis].Enable();
    }

    public void DisableAxis(int axis)
    {
        lock (_gate) _axes[axis].Disable();
    }

    public void HomeAxis(int axis)
    {
        lock (_gate) _axes[axis].Home(new MotionProfile());
    }

    public void MoveAbsolute(int axis, double position, MotionProfile profile)
    {
        lock (_gate) _axes[axis].MoveTo(position, profile);
    }

    public void MoveVelocity(int axis, double velocity)
    {
        lock (_gate) _axes[axis].MoveVelocity(velocity, new MotionProfile { Acceleration = 500, Deceleration = 500 });
    }

    public void Jog(int axis, double velocity, bool positive)
    {
        var v = positive ? Math.Abs(velocity) : -Math.Abs(velocity);
        lock (_gate) _axes[axis].MoveVelocity(v, new MotionProfile { Acceleration = 500, Deceleration = 500 });
    }

    public void Stop(int axis, bool decel)
    {
        lock (_gate) _axes[axis].Stop(decel);
    }

    public void StopAll()
    {
        lock (_gate)
        {
            foreach (var a in _axes) a.Stop(false);
        }
    }

    public void LinearInterpolation(int[] axes, double[] targets, MotionProfile profile)
    {
        if (axes.Length != targets.Length)
            throw new ArgumentException("axes 与 targets 长度必须一致");

        lock (_gate)
        {
            var start = new double[axes.Length];
            var dist = new double[axes.Length];
            for (int i = 0; i < axes.Length; i++)
            {
                start[i] = _axes[axes[i]].CommandPosition;
                dist[i] = Math.Abs(targets[i] - start[i]);
            }

            double maxDist = dist.Max();
            for (int i = 0; i < axes.Length; i++)
            {
                // 各轴按距离比例缩放速度，使所有轴同时到达 → 多轴直线联动
                var p = profile.Clone();
                if (maxDist > 1e-9)
                    p.Velocity = Math.Abs(profile.Velocity) * (dist[i] / maxDist);
                _axes[axes[i]].MoveTo(targets[i], p);
            }
        }
    }

    public void CircularInterpolation(int[] axes, double[] center, double[] end, MotionProfile profile)
    {
        // 圆弧插补需路径级生成器，Phase 4 对接雷赛卡时实装；仿真侧暂不支持。
        throw new NotSupportedException("圆弧插补将在 Phase 4（雷赛卡）实装。");
    }

    public void SetFeedforward(int axis, FeedforwardConfig ff)
    {
        lock (_gate) _axes[axis].SetFeedforward(ff);
    }

    // ---- 读取 ----

    public double GetCommandPosition(int axis)
    {
        lock (_gate) return _axes[axis].CommandPosition;
    }

    public double GetActualPosition(int axis)
    {
        lock (_gate) return _axes[axis].ActualPosition;
    }

    public double GetVelocity(int axis)
    {
        lock (_gate) return _axes[axis].CommandVelocity;
    }

    public double GetFollowingError(int axis)
    {
        lock (_gate) return _axes[axis].FollowingError;
    }

    public AxisState GetAxisState(int axis)
    {
        lock (_gate) return _axes[axis].State;
    }

    public void Dispose() => Shutdown();
}
