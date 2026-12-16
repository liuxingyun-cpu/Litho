namespace Litho.Core.SecsGem;

/// <summary>
/// SECS/GEM 门面（E37 HSMS 传输 + E5 报文 + E30 行为），隔离 Secs4Net 细节。
/// 状态/报文变化通过 Prism 事件广播（见 Litho.Core.Events）。
/// </summary>
public interface ISecsGemService : IDisposable
{
    GemCommunicationState CommunicationState { get; }
    GemControlState ControlState { get; }
    bool IsStarted { get; }

    void Start();
    void Stop();

    /// <summary>通信使能（决定是否接受 S1F13 Establish Communications）。</summary>
    void EnableCommunication();
    void DisableCommunication();

    /// <summary>切换控制状态（OFFLINE / ONLINE-LOCAL / ONLINE-REMOTE）。</summary>
    void SetControlState(GemControlState state);

    /// <summary>上报事件（CEID → S6F11）。</summary>
    void ReportEvent(int ceid, IReadOnlyList<GemReportVariable> variables);

    /// <summary>上报报警（ALID → S5F1）。</summary>
    void RaiseAlarm(int alid, string text);

    /// <summary>清除报警（ALID → S5F17）。</summary>
    void ClearAlarm(int alid, string text);
}
