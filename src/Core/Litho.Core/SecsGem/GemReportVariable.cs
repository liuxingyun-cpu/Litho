namespace Litho.Core.SecsGem;

/// <summary>事件报告中的变量（SVID + 值，映射 S6F11 的 SVID/SV）。</summary>
public record GemReportVariable(int Svid, string Value);
