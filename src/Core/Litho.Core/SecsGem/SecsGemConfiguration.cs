namespace Litho.Core.SecsGem;

/// <summary>SECS/GEM 连接配置（HSMS/E37 参数 + 设备标识）。</summary>
public class SecsGemConfiguration
{
    public ushort DeviceId { get; set; }

    /// <summary>true=主动连接（Host 角色），false=被动监听（Equipment 角色，光刻机默认）。</summary>
    public bool IsActive { get; set; }

    public string IpAddress { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 5000;

    /// <summary>设备型号（S1F2 的 MDLN）。</summary>
    public string ModelType { get; set; } = "LITHO-01";

    /// <summary>软件版本（S1F2 的 SOFTREV）。</summary>
    public string SoftwareRevision { get; set; } = "1.0.0";
}
