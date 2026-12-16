namespace Litho.Core.SecsGem;

/// <summary>GEM 通信状态（E30 Communication State）。</summary>
public enum GemCommunicationState
{
    Disabled = 0,          // 通信禁止
    Enabled = 1,           // 通信允许（等待连接）
    NotCommunicating = 2,  // 已使能但未建立/已断开
    Communicating = 3,     // 已建立 HSMS 会话（Selected）
}
