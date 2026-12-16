namespace Litho.Core.Equipment;

/// <summary>
/// 设备控制器门面：组合状态机 + 报警 + 看门狗，并联动运动控制器。
/// （Error → 安全停止所有轴；Reset 需先确认活动报警；看门狗监测运动心跳。）
/// </summary>
public interface IEquipmentController : IDisposable
{
    EquipmentState CurrentState { get; }
    IReadOnlyList<EquipmentAlarm> Alarms { get; }

    IReadOnlyList<EquipmentCommand> GetAvailableCommands();

    bool TryCommand(EquipmentCommand command);
    void Fault(string reason);

    /// <summary>复位（Error→Idle）；存在活动报警时返回 false。</summary>
    bool Reset();

    void AcknowledgeAlarm(Guid alarmId);

    void StartWatchdog();
    void StopWatchdog();
}
