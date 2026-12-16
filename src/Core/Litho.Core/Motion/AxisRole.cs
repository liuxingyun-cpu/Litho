namespace Litho.Core.Motion;

/// <summary>轴的工艺角色（光刻机典型精密轴 + 预留，共 13 个）。</summary>
public enum AxisRole
{
    Unassigned = 0,
    StageX,          // 工件台 X
    StageY,          // 工件台 Y
    StageZ,          // 工件台 Z
    Theta,           // 旋转轴
    FocusZ,          // 聚焦轴
    MaskX,           // 掩模台 X
    MaskY,           // 掩模台 Y
    AlignmentX,      // 对准 X
    AlignmentY,      // 对准 Y
    AlignmentTheta,  // 对准旋转
    Axis12,          // 预留
    Axis13,          // 预留
}
