namespace Litho.Core.Equipment;

/// <summary>设备级状态（对齐 GEM Control/Process State 的基础态）。</summary>
public enum EquipmentState
{
    Idle = 0,
    Running = 1,
    Pause = 2,
    Error = 3,
}
