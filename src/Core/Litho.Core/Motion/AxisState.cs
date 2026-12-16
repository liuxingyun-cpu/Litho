namespace Litho.Core.Motion;

/// <summary>轴的运行状态（对齐 PLCopen / CiA 402 运动语义）。</summary>
public enum AxisState
{
    Disabled = 0,
    StandStill = 1,
    Homing = 2,
    Moving = 3,
    Error = 4,
}
