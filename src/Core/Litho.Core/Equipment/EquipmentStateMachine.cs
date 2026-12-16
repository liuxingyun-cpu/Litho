namespace Litho.Core.Equipment;

/// <summary>
/// 手写“状态转换表”式状态机，保证转换合法性与可控性（不用黑盒库）。
/// 转换表：
///   Idle    --Start-->  Running
///   Running --Pause-->  Pause ; --Complete/Abort--> Idle ; --Fault--> Error
///   Pause   --Resume--> Running ; --Abort--> Idle ; --Fault--> Error
///   Error   --Reset-->  Idle（需操作员确认，守卫在控制器层）
/// </summary>
public class EquipmentStateMachine : IEquipmentStateMachine
{
    private static readonly Dictionary<EquipmentState, Dictionary<EquipmentCommand, EquipmentState>> Transitions = new()
    {
        [EquipmentState.Idle] = new()
        {
            [EquipmentCommand.Start] = EquipmentState.Running,
        },
        [EquipmentState.Running] = new()
        {
            [EquipmentCommand.Pause] = EquipmentState.Pause,
            [EquipmentCommand.Complete] = EquipmentState.Idle,
            [EquipmentCommand.Abort] = EquipmentState.Idle,
            [EquipmentCommand.Fault] = EquipmentState.Error,
        },
        [EquipmentState.Pause] = new()
        {
            [EquipmentCommand.Resume] = EquipmentState.Running,
            [EquipmentCommand.Abort] = EquipmentState.Idle,
            [EquipmentCommand.Fault] = EquipmentState.Error,
        },
        [EquipmentState.Error] = new()
        {
            [EquipmentCommand.Reset] = EquipmentState.Idle,
        },
    };

    private readonly object _gate = new();
    private EquipmentState _current = EquipmentState.Idle;

    public EquipmentState CurrentState
    {
        get { lock (_gate) return _current; }
    }

    public event EventHandler<EquipmentStateChangedEventArgs>? StateChanged;

    public bool TryTransition(EquipmentCommand command)
    {
        EquipmentState from;
        EquipmentState to;
        lock (_gate)
        {
            from = _current;
            if (!Transitions.TryGetValue(from, out var map) || !map.TryGetValue(command, out to))
                return false;
            _current = to;
        }

        StateChanged?.Invoke(this, new EquipmentStateChangedEventArgs(from, to, command));
        return true;
    }

    public IReadOnlyList<EquipmentCommand> GetAvailableCommands()
    {
        lock (_gate)
        {
            return Transitions.TryGetValue(_current, out var map)
                ? map.Keys.ToArray()
                : Array.Empty<EquipmentCommand>();
        }
    }
}
