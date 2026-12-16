namespace Litho.Core.SecsGem;

public enum SecsMessageDirection
{
    Incoming,
    Outgoing,
}

/// <summary>报文日志条目（UI 面板展示收发记录）。</summary>
public class SecsGemMessageLogEntry
{
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public SecsMessageDirection Direction { get; set; }
    public string Name { get; set; } = string.Empty;      // 如 "S1F1"
    public string Summary { get; set; } = string.Empty;
}
