namespace Litho.Core.Equipment;

/// <summary>触发状态转换的命令/事件。</summary>
public enum EquipmentCommand
{
    Start,
    Pause,
    Resume,
    Complete,
    Abort,
    Fault,
    Reset,
}
