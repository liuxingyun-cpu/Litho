namespace Litho.Motion.Leadshine;

/// <summary>SDK 返回的单轴状态快照（由具体 SDK 实现填充，对齐 CiA 402 状态字/控制字语义）。</summary>
public readonly record struct LeadshineAxisStatus(
    bool Enabled,
    bool InMotion,
    bool InPosition,
    bool Error,
    bool Homed,
    bool PositiveLimit,
    bool NegativeLimit);
