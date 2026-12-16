using Litho.Core.Equipment;
using Litho.Core.Events;
using Litho.Core.Motion;
using Prism.Events;

namespace Litho.Infrastructure.Equipment;

/// <summary>
/// 设备控制器门面：组合状态机 + 报警 + 看门狗，并联动运动控制器。
/// - 进入 Error：安全停止所有轴 + 触发报警
/// - Reset：需无活动报警（操作员先确认）
/// - 看门狗：Running/Pause 时监测运动控制器心跳，超时自动 Fault
/// </summary>
public class EquipmentController : IEquipmentController
{
    private readonly IEquipmentStateMachine _stateMachine;
    private readonly IMotionController _motion;
    private readonly IEventAggregator _events;
    private readonly List<EquipmentAlarm> _alarms = new();
    private readonly object _gate = new();

    private string _faultReason = string.Empty;
    private long _lastHeartbeatTicks = DateTime.UtcNow.Ticks;
    private CancellationTokenSource? _watchdogCts;
    private Task? _watchdogTask;
    private int _alarmCounter;

    public EquipmentState CurrentState => _stateMachine.CurrentState;

    public IReadOnlyList<EquipmentAlarm> Alarms
    {
        get { lock (_gate) return _alarms.ToList(); }
    }

    public EquipmentController(
        IEquipmentStateMachine stateMachine,
        IMotionController motion,
        IEventAggregator events)
    {
        _stateMachine = stateMachine;
        _motion = motion;
        _events = events;
        _stateMachine.StateChanged += OnStateMachineChanged;

        // 以运动控制器的位置广播（100Hz）作为“心跳”信号
        events.GetEvent<AxisPositionChangedEvent>().Subscribe(
            _ => UpdateHeartbeat(),
            ThreadOption.BackgroundThread);
    }

    private void UpdateHeartbeat() =>
        Volatile.Write(ref _lastHeartbeatTicks, DateTime.UtcNow.Ticks);

    private void OnStateMachineChanged(object? sender, EquipmentStateChangedEventArgs e)
    {
        if (e.To == EquipmentState.Error)
        {
            _motion.StopAll(); // 故障 → 安全停止所有轴
            RaiseAlarm(new EquipmentAlarm
            {
                Code = 1000 + Interlocked.Increment(ref _alarmCounter),
                Message = string.IsNullOrEmpty(_faultReason) ? $"设备故障（{e.Command}）" : _faultReason,
                Severity = "Error",
            });
        }

        _events.GetEvent<EquipmentStateChangedEvent>().Publish(
            new EquipmentStateChangedEvent.Payload(e.From, e.To, e.Command));
    }

    public IReadOnlyList<EquipmentCommand> GetAvailableCommands() => _stateMachine.GetAvailableCommands();

    public bool TryCommand(EquipmentCommand command) => _stateMachine.TryTransition(command);

    public void Fault(string reason)
    {
        _faultReason = reason;
        _stateMachine.TryTransition(EquipmentCommand.Fault);
    }

    public bool Reset()
    {
        lock (_gate)
        {
            if (_alarms.Any(a => a.IsActive))
                return false; // 存在活动报警，需先确认
        }
        return _stateMachine.TryTransition(EquipmentCommand.Reset);
    }

    public void AcknowledgeAlarm(Guid alarmId)
    {
        EquipmentAlarm? changed = null;
        lock (_gate)
        {
            var alarm = _alarms.FirstOrDefault(a => a.Id == alarmId);
            if (alarm is not null && alarm.IsActive)
            {
                alarm.IsActive = false;
                alarm.AcknowledgedAt = DateTimeOffset.Now;
                changed = alarm;
            }
        }

        // 锁外发布，驱动 GEM 上报 S5F17（报警清除）
        if (changed is not null)
            _events.GetEvent<AlarmChangedEvent>().Publish(new AlarmChangedEvent.Payload(changed));
    }

    private void RaiseAlarm(EquipmentAlarm alarm)
    {
        lock (_gate) _alarms.Add(alarm);
        _events.GetEvent<AlarmChangedEvent>().Publish(new AlarmChangedEvent.Payload(alarm));
    }

    public void StartWatchdog()
    {
        if (_watchdogTask is not null) return;
        _watchdogCts = new CancellationTokenSource();
        _watchdogTask = Task.Run(() => WatchdogLoopAsync(_watchdogCts.Token));
    }

    private async Task WatchdogLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(ct))
        {
            var state = CurrentState;
            if (state is EquipmentState.Running or EquipmentState.Pause)
            {
                var idleTicks = DateTime.UtcNow.Ticks - Volatile.Read(ref _lastHeartbeatTicks);
                if (idleTicks > TimeSpan.FromSeconds(2).Ticks)
                    Fault("运动控制器无心跳（看门狗超时）");
            }
        }
    }

    public void StopWatchdog()
    {
        _watchdogCts?.Cancel();
        try { _watchdogTask?.Wait(1000); } catch { /* 忽略取消/超时 */ }
        _watchdogTask = null;
        _watchdogCts = null;
    }

    public void Dispose() => StopWatchdog();
}
