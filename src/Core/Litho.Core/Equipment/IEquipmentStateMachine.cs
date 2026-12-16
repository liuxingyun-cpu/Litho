namespace Litho.Core.Equipment;

/// <summary>设备状态机（领域层，不依赖任何框架，便于单测）。</summary>
public interface IEquipmentStateMachine
{
    EquipmentState CurrentState { get; }

    event EventHandler<EquipmentStateChangedEventArgs>? StateChanged;

    /// <summary>尝试执行一次状态转换；非法转换返回 false（不抛异常，避免“死机”）。</summary>
    bool TryTransition(EquipmentCommand command);

    /// <summary>当前状态允许的命令集合。</summary>
    IReadOnlyList<EquipmentCommand> GetAvailableCommands();
}
