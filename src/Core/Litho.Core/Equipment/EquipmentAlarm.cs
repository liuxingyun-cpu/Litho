namespace Litho.Core.Equipment;

/// <summary>设备报警（后续映射为 GEM 的 ALID + S5F1/S5F17）。</summary>
public class EquipmentAlarm
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int Code { get; set; }
    public string Message { get; set; } = string.Empty;
    public string Severity { get; set; } = "Error";
    public DateTimeOffset RaisedAt { get; set; } = DateTimeOffset.Now;

    /// <summary>是否仍处于活动状态（操作员确认后置 false）。</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset? AcknowledgedAt { get; set; }
}
