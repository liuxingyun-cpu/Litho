using Litho.Core.Events;
using Litho.Core.SecsGem;
using Prism.Events;
using Secs4Net;
using Serilog;

namespace Litho.Infrastructure.SecsGem;

/// <summary>把 Secs4Net 的收发报文转发到 Serilog 与 Prism 报文日志事件（供 UI 面板展示）。</summary>
public class SecsLogger : ISecsGemLogger
{
    private readonly IEventAggregator _events;

    public SecsLogger(IEventAggregator events) => _events = events;

    public void MessageIn(SecsMessage msg, int id)
    {
        Log.Debug("[SECS] <<< S{Stream}F{Function} (id={Id})", msg.S, msg.F, id);
        Publish(msg, SecsMessageDirection.Incoming);
    }

    public void MessageOut(SecsMessage msg, int id)
    {
        Log.Debug("[SECS] >>> S{Stream}F{Function} (id={Id})", msg.S, msg.F, id);
        Publish(msg, SecsMessageDirection.Outgoing);
    }

    private void Publish(SecsMessage msg, SecsMessageDirection direction)
    {
        _events.GetEvent<SecsGemMessageLoggedEvent>().Publish(new SecsGemMessageLogEntry
        {
            Direction = direction,
            Name = $"S{msg.S}F{msg.F}",
            Summary = Describe(msg.S, msg.F),
        });
    }

    public void Debug(string msg) => Log.Debug("[SECS] {Msg}", msg);
    public void Info(string msg) => Log.Information("[SECS] {Msg}", msg);
    public void Warning(string msg) => Log.Warning("[SECS] {Msg}", msg);
    public void Error(string msg) => Log.Error("[SECS] {Msg}", msg);
    public void Error(string msg, Exception ex) => Log.Error(ex, "[SECS] {Msg}", msg);
    public void Error(string msg, SecsMessage? message, Exception? ex) =>
        Log.Error(ex, "[SECS] {Msg} (S{Stream}F{Function})", msg, message?.S, message?.F);

    private static readonly Dictionary<(byte, byte), string> Descriptions = new()
    {
        [(1, 1)] = "Are You There",
        [(1, 2)] = "On Line Data",
        [(1, 13)] = "Establish Communications Request",
        [(1, 14)] = "Establish Communications Acknowledge",
        [(1, 15)] = "Request OFF-LINE",
        [(1, 16)] = "OFF-LINE Acknowledge",
        [(1, 17)] = "Request ON-LINE",
        [(1, 18)] = "ON-LINE Acknowledge",
        [(2, 17)] = "Date and Time Request",
        [(2, 18)] = "Date and Time Data",
        [(2, 41)] = "Host Command",
        [(2, 42)] = "Host Command Acknowledge",
        [(5, 1)] = "Alarm Report",
        [(5, 2)] = "Alarm Report Acknowledge",
        [(5, 17)] = "Alarm Clear",
        [(5, 18)] = "Alarm Clear Acknowledge",
        [(6, 11)] = "Event Report",
        [(6, 12)] = "Event Report Acknowledge",
        [(7, 1)] = "Process Program Load Inquire",
        [(7, 2)] = "Process Program Load Grant",
        [(7, 3)] = "Process Program Send",
        [(7, 4)] = "Process Program Send Acknowledge",
        [(7, 5)] = "Process Program Request",
        [(7, 6)] = "Process Program Data",
    };

    /// <summary>返回 SxFy 的语义名称（用于日志/UI 展示）。</summary>
    public static string Describe(byte s, byte f) =>
        Descriptions.TryGetValue((s, f), out var d) ? d : string.Empty;
}
