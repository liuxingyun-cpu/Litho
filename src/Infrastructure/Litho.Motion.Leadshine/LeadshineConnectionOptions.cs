namespace Litho.Motion.Leadshine;

/// <summary>
/// 雷赛卡连接参数。
/// PCI/PCIe 卡用 <see cref="CardId"/>；网口型控制器（EMC/BAC 系列）用 <see cref="IpAddress"/>。
/// 脉冲型卡（非 _unit 函数）用 <see cref="PulsePerMm"/> 做单位换算；EMC-E 的 _unit 函数本身即物理单位，忽略此项。
/// </summary>
public class LeadshineConnectionOptions
{
    /// <summary>卡号（PCI/PCIe 多卡时用；网口型可忽略）。</summary>
    public short CardId { get; set; } = 0;

    /// <summary>网口型控制器 IP 地址（EMC/BAC 系列）；PCI 卡为 null。</summary>
    public string? IpAddress { get; set; }

    /// <summary>脉冲当量（脉冲/mm），仅脉冲型卡换算用。</summary>
    public double PulsePerMm { get; set; } = 1000.0;

    /// <summary>轴数（默认 13）。</summary>
    public int AxisCount { get; set; } = 13;
}
