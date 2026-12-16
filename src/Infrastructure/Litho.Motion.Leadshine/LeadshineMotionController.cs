using System.Diagnostics;
using Litho.Core.Events;
using Litho.Core.Motion;
using Prism.Events;

namespace Litho.Motion.Leadshine;

/// <summary>
/// 雷赛 EtherCAT 主站卡适配器：把 SDK 原语（使能/状态字/点位/速度/停止）映射为
/// PLCopen 语义的 <see cref="IMotionController"/>，并通过后台周期任务轮询状态、
/// 广播位置/状态事件（兼作设备看门狗心跳）。
/// SDK 细节由 <see cref="ILeadshineSdk"/> 隔离：联调前用 <see cref="SimulatedLeadshineSdk"/>，
/// 接入真实卡后切换为 <see cref="LtdmcSdk"/>。
/// </summary>
public class LeadshineMotionController : IMotionController
{
    private readonly IEventAggregator _events;
    private readonly EquipmentConfiguration _config;
    private readonly ILeadshineSdk _sdk;
    private readonly LeadshineConnectionOptions _options;

    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private AxisState[] _prevStates = Array.Empty<AxisState>();
    private bool _sdkReady;

    public int AxisCount => _config.AxisCount;

    public bool IsInitialized => _loopTask is not null;

    public LeadshineMotionController(
        IEventAggregator events,
        EquipmentConfiguration config,
        ILeadshineSdk sdk,
        LeadshineConnectionOptions options)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _sdk = sdk ?? throw new ArgumentNullException(nameof(sdk));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public void Initialize()
    {
        if (_loopTask is not null) return;

        _sdk.Initialize(_options);
        _sdkReady = true;

        _prevStates = new AxisState[AxisCount];
        for (int i = 0; i < AxisCount; i++)
            _prevStates[i] = GetAxisState(i);

        _cts = new CancellationTokenSource();
        _loopTask = Task.Run(() => RunLoopAsync(_cts.Token));
    }

    public void Shutdown()
    {
        _cts?.Cancel();
        try { _loopTask?.Wait(1000); } catch { /* 忽略取消/超时 */ }
        _loopTask = null;
        _cts = null;

        _sdk.Shutdown();
        _sdkReady = false;
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        double lastPublish = 0;
        const double periodMs = 2.0;     // 轮询周期 ~500Hz
        const double publishMs = 10.0;   // UI 广播节流 ~100Hz

        while (!ct.IsCancellationRequested)
        {
            double now = sw.Elapsed.TotalMilliseconds;

            CollectAndBroadcastStates();

            if (now - lastPublish >= publishMs)
            {
                lastPublish = now;
                PublishPositions();
            }

            try { await Task.Delay(TimeSpan.FromMilliseconds(periodMs), ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private void CollectAndBroadcastStates()
    {
        var changes = new List<AxisStateChangedEvent.Payload>();
        for (int i = 0; i < AxisCount; i++)
        {
            var state = GetAxisState(i);
            if (state != _prevStates[i])
            {
                _prevStates[i] = state;
                changes.Add(new AxisStateChangedEvent.Payload(i, state));
            }
        }
        foreach (var c in changes)
            _events.GetEvent<AxisStateChangedEvent>().Publish(c);
    }

    private void PublishPositions()
    {
        for (int i = 0; i < AxisCount; i++)
        {
            var cmd = _sdk.GetCommandPosition(i);
            var actual = _sdk.GetActualPosition(i);
            var payload = new AxisPositionChangedEvent.Payload(
                i, cmd, actual, _sdk.GetVelocity(i), Math.Abs(actual - cmd));
            _events.GetEvent<AxisPositionChangedEvent>().Publish(payload);
        }
    }

    // ---- 指令 ----

    public void EnableAxis(int axis)
    {
        EnsureReady();
        _sdk.EnableAxis(axis);
    }

    public void DisableAxis(int axis)
    {
        EnsureReady();
        _sdk.DisableAxis(axis);
    }

    public void HomeAxis(int axis)
    {
        EnsureReady();
        _sdk.Home(axis, 50.0); // 回零速度默认 50 mm/s（可后续配置化）
    }

    public void MoveAbsolute(int axis, double position, MotionProfile profile)
    {
        EnsureReady();
        _sdk.MoveAbsolute(axis, position, profile.Velocity, profile.Acceleration, profile.Deceleration);
    }

    public void MoveVelocity(int axis, double velocity)
    {
        EnsureReady();
        _sdk.MoveVelocity(axis, velocity, 500.0);
    }

    public void Jog(int axis, double velocity, bool positive)
    {
        EnsureReady();
        var v = positive ? Math.Abs(velocity) : -Math.Abs(velocity);
        _sdk.MoveVelocity(axis, v, 500.0);
    }

    public void Stop(int axis, bool decel)
    {
        EnsureReady();
        _sdk.Stop(axis, decel);
    }

    public void StopAll()
    {
        EnsureReady();
        for (int i = 0; i < AxisCount; i++)
            _sdk.Stop(i, false); // 安全停止：立即
    }

    public void LinearInterpolation(int[] axes, double[] targets, MotionProfile profile)
    {
        EnsureReady();
        if (axes.Length != targets.Length)
            throw new ArgumentException("axes 与 targets 长度必须一致");

        // 简化实现：各轴按距离比例缩放速度 → 同时到达（直线联动近似）。
        // 真实多轴插补需调用雷赛轴组/坐标系函数（如 dmc_set_vector_profile_multicoor），联调时接入。
        var start = new double[axes.Length];
        var dist = new double[axes.Length];
        for (int i = 0; i < axes.Length; i++)
        {
            start[i] = _sdk.GetCommandPosition(axes[i]);
            dist[i] = Math.Abs(targets[i] - start[i]);
        }

        double maxDist = dist.Length > 0 ? dist.Max() : 0;
        for (int i = 0; i < axes.Length; i++)
        {
            var p = profile.Clone();
            if (maxDist > 1e-9)
                p.Velocity = Math.Abs(profile.Velocity) * (dist[i] / maxDist);
            _sdk.MoveAbsolute(axes[i], targets[i], p.Velocity, p.Acceleration, p.Deceleration);
        }
    }

    public void CircularInterpolation(int[] axes, double[] center, double[] end, MotionProfile profile)
    {
        // 圆弧插补需路径级生成器 + 雷赛圆弧插补函数（3 轴空间圆弧），联调阶段接入。
        throw new NotSupportedException("圆弧插补将在联调阶段接入雷赛圆弧插补函数。");
    }

    public void SetFeedforward(int axis, FeedforwardConfig ff)
    {
        EnsureReady();
        // 映射到雷赛前馈参数：KffV → 速度前馈，KffA → 转矩（加速度）前馈
        _sdk.SetFeedforward(axis, ff.VelocityFeedforward, ff.AccelerationFeedforward);
    }

    // ---- 读取 ----

    public double GetCommandPosition(int axis) => _sdkReady ? _sdk.GetCommandPosition(axis) : 0;

    public double GetActualPosition(int axis) => _sdkReady ? _sdk.GetActualPosition(axis) : 0;

    public double GetVelocity(int axis) => _sdkReady ? _sdk.GetVelocity(axis) : 0;

    public double GetFollowingError(int axis) =>
        _sdkReady ? Math.Abs(_sdk.GetActualPosition(axis) - _sdk.GetCommandPosition(axis)) : 0;

    public AxisState GetAxisState(int axis)
    {
        if (!_sdkReady) return AxisState.Disabled;
        return MapState(_sdk.GetAxisStatus(axis));
    }

    /// <summary>把 SDK 状态快照映射为 PLCopen 轴状态。</summary>
    internal static AxisState MapState(LeadshineAxisStatus s)
    {
        if (s.Error) return AxisState.Error;
        if (!s.Enabled) return AxisState.Disabled;
        if (s.InMotion) return AxisState.Moving;
        return AxisState.StandStill;
    }

    private void EnsureReady()
    {
        if (!_sdkReady)
            throw new InvalidOperationException("运动控制器未初始化，请先调用 Initialize()。");
    }

    public void Dispose() => Shutdown();
}
