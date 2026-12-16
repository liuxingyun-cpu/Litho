using Litho.Core.Equipment;
using Litho.Core.Events;
using Litho.Core.Recipe;
using Litho.Core.SecsGem;
using Microsoft.Extensions.Options;
using Prism.Events;
using Secs4Net;
using Serilog;
using Item = Secs4Net.Item;

namespace Litho.Infrastructure.SecsGem;

/// <summary>
/// GEM 设备服务（E30 行为）：
/// - E37/HSMS 传输由 Secs4Net 承载（被动监听/主动连接）
/// - E5 报文路由：S1F1/S1F13/S1F15/S1F17/S2F17/S2F41/S7 → 对应应答
/// - 主动上报：S5F1/S5F17（报警）、S6F11（事件）
/// - 与设备状态机、Recipe 打通；断链时 Spooling 缓存
/// </summary>
public class GemEquipmentService : ISecsGemService
{
    private readonly SecsGemConfiguration _config;
    private readonly IEquipmentController _equipment;
    private readonly IRecipeRepository _recipes;
    private readonly IEventAggregator _events;

    private Secs4Net.SecsGem? _gem;
    private HsmsConnection? _connection;
    private CancellationTokenSource? _cts;
    private Task? _messageLoop;
    private Task? _statePollLoop;

    private readonly Queue<SecsMessage> _spool = new();
    private readonly object _spoolGate = new();

    private bool _commEnabled; // 默认禁止通信，需操作员显式“使能通信”后方接受 S1F13
    private GemCommunicationState _commState = GemCommunicationState.Disabled;
    private GemControlState _controlState = GemControlState.Offline;

    public GemCommunicationState CommunicationState => _commState;
    public GemControlState ControlState => _controlState;
    public bool IsStarted => _gem is not null;

    public GemEquipmentService(
        SecsGemConfiguration config,
        IEquipmentController equipment,
        IRecipeRepository recipes,
        IEventAggregator events)
    {
        _config = config;
        _equipment = equipment;
        _recipes = recipes;
        _events = events;

        // 设备状态变化 → 事件上报；报警变化 → S5F1/S5F17
        events.GetEvent<EquipmentStateChangedEvent>().Subscribe(OnEquipmentStateChanged, ThreadOption.BackgroundThread);
        events.GetEvent<AlarmChangedEvent>().Subscribe(OnAlarmChanged, ThreadOption.BackgroundThread);
    }

    public void Start()
    {
        if (_gem is not null) return;

        var options = Options.Create(new SecsGemOptions
        {
            DeviceId = _config.DeviceId,
            IsActive = _config.IsActive,
            IpAddress = _config.IpAddress,
            Port = _config.Port,
        });

        var logger = new SecsLogger(_events);
        _connection = new HsmsConnection(options, logger);
        _gem = new Secs4Net.SecsGem(options, _connection, logger);

        _cts = new CancellationTokenSource();
        _ = Task.Run(() => _connection.Start(_cts.Token), _cts.Token);
        _messageLoop = Task.Run(() => MessageLoopAsync(_cts.Token));
        _statePollLoop = Task.Run(() => StatePollLoopAsync(_cts.Token));

        Log.Information("[SECS] GEM 服务已启动（{Role} {Ip}:{Port}）",
            _config.IsActive ? "主动" : "被动", _config.IpAddress, _config.Port);
    }

    public void Stop()
    {
        if (_gem is null) return;

        _cts?.Cancel();
        try { _messageLoop?.Wait(1500); } catch { /* 忽略 */ }
        try { _statePollLoop?.Wait(1500); } catch { /* 忽略 */ }

        _gem.Dispose();
        _gem = null;
        _connection = null;
        _cts?.Dispose();
        _cts = null;
        _messageLoop = null;
        _statePollLoop = null;

        lock (_spoolGate)
        {
            while (_spool.Count > 0) _spool.Dequeue().Dispose();
        }

        SetCommState(GemCommunicationState.Disabled);
    }

    public void EnableCommunication()
    {
        _commEnabled = true;
        SetCommState(ComputeCommState());
    }

    public void DisableCommunication()
    {
        _commEnabled = false;
        SetCommState(GemCommunicationState.Disabled);
    }

    public void SetControlState(GemControlState state)
    {
        if (_controlState == state) return;
        _controlState = state;
        _events.GetEvent<GemControlStateChangedEvent>().Publish(new GemControlStateChangedEvent.Payload(state));
    }

    // ---- 主动上报 ----

    public void RaiseAlarm(int alid, string text)
    {
        var msg = new SecsMessage(5, 1, true)
        {
            Name = "Alarm Report",
            SecsItem = Item.L(new Item[]
            {
                Item.B(new byte[] { 0x80 }),        // ALCD: bit7=1 报警置位
                Item.U4(new uint[] { (uint)alid }),
                Item.A(text),
            }),
        };
        _ = SendAsyncSafe(msg);
    }

    public void ClearAlarm(int alid, string text)
    {
        var msg = new SecsMessage(5, 17, true)
        {
            Name = "Alarm Clear",
            SecsItem = Item.L(new Item[]
            {
                Item.B(new byte[] { 0x00 }),        // ALCD: bit7=0 报警清除
                Item.U4(new uint[] { (uint)alid }),
                Item.A(text),
            }),
        };
        _ = SendAsyncSafe(msg);
    }

    public void ReportEvent(int ceid, IReadOnlyList<GemReportVariable> variables)
    {
        var varItems = new List<Item>(variables.Count);
        foreach (var v in variables)
            varItems.Add(Item.L(new Item[] { Item.U4(new uint[] { (uint)v.Svid }), Item.A(v.Value) }));

        var msg = new SecsMessage(6, 11, true)
        {
            Name = "Event Report",
            SecsItem = Item.L(new Item[]
            {
                Item.U4(new uint[] { 0 }),          // DATAID
                Item.U4(new uint[] { (uint)ceid }), // CEID
                Item.L(new Item[]                   // reports
                {
                    Item.L(new Item[]               // 单条 report
                    {
                        Item.U4(new uint[] { 1 }),  // RPTID
                        Item.L(varItems),           // SVID/SV 列表
                    }),
                }),
            }),
        };
        _ = SendAsyncSafe(msg);
    }

    // ---- 报文路由（E5）----

    private async Task MessageLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var e in _gem!.GetPrimaryMessageAsync(ct))
            {
                using var primary = e.PrimaryMessage;
                using var reply = BuildReply(primary);
                if (reply is not null)
                    await e.TryReplyAsync(reply, ct);
            }
        }
        catch (OperationCanceledException) { /* 正常退出 */ }
        catch (Exception ex)
        {
            Log.Error(ex, "[SECS] 消息循环异常");
        }
    }

    private SecsMessage? BuildReply(SecsMessage primary)
    {
        try
        {
            int s = primary.S;
            int f = primary.F;
            return (s, f) switch
            {
                (1, 1) => BuildS1F2(),
                (1, 13) => BuildS1F14(),
                (1, 15) => BuildS1F16(),
                (1, 17) => BuildS1F18(),
                (2, 17) => BuildS2F18(),
                (2, 41) => BuildS2F42(primary),
                (7, 1) => BuildS7F2(),
                (7, 3) => BuildS7F4(primary),
                (7, 5) => BuildS7F6(),
                _ => null, // 未识别报文不回复
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[SECS] 处理 S{Stream}F{Function} 失败", primary.S, primary.F);
            return null;
        }
    }

    private SecsMessage NewReply(byte s, byte f, Item item) => new(s, f, true)
    {
        Name = SecsLogger.Describe(s, f),
        SecsItem = item,
    };

    private SecsMessage BuildS1F2() =>
        NewReply(1, 2, Item.L(new Item[] { Item.A(_config.ModelType), Item.A(_config.SoftwareRevision) }));

    private SecsMessage BuildS1F14()
    {
        byte commack = _commEnabled ? (byte)0 : (byte)1;
        return NewReply(1, 14, Item.L(new Item[]
        {
            Item.B(new[] { commack }),
            Item.A(_config.ModelType),
            Item.A(_config.SoftwareRevision),
        }));
    }

    private SecsMessage BuildS1F16()
    {
        SetControlState(GemControlState.Offline);
        return NewReply(1, 16, Item.L(new Item[] { Item.B(new byte[] { 0 }) }));
    }

    private SecsMessage BuildS1F18()
    {
        SetControlState(GemControlState.OnlineRemote);
        return NewReply(1, 18, Item.L(new Item[] { Item.B(new byte[] { 0 }) }));
    }

    private SecsMessage BuildS2F18()
    {
        var t = DateTime.Now.ToString("yyMMddHHmmss");
        return NewReply(2, 18, Item.L(new Item[] { Item.A(t) }));
    }

    private SecsMessage BuildS2F42(SecsMessage primary)
    {
        byte hcack;
        if (_controlState != GemControlState.OnlineRemote)
        {
            hcack = 1; // 非 REMOTE 模式拒绝
        }
        else
        {
            var items = primary.SecsItem?.Items ?? Array.Empty<Item>();
            var rcmd = items.Length > 0 ? items[0].GetString() : string.Empty;
            var ok = rcmd switch
            {
                "START" => _equipment.TryCommand(EquipmentCommand.Start),
                "STOP" => _equipment.TryCommand(EquipmentCommand.Abort),
                "PAUSE" => _equipment.TryCommand(EquipmentCommand.Pause),
                "RESUME" => _equipment.TryCommand(EquipmentCommand.Resume),
                _ => false,
            };
            hcack = ok ? (byte)0 : (byte)2; // 0=接受 2=命令/参数非法
        }
        return NewReply(2, 42, Item.L(new Item[] { Item.B(new[] { hcack }) }));
    }

    private SecsMessage BuildS7F2()
    {
        var active = _recipes.GetActive();
        var ppid = active?.Name ?? string.Empty;
        return NewReply(7, 2, Item.L(new Item[]
        {
            Item.A(ppid),
            Item.U1(new byte[] { (byte)Math.Min(ppid.Length, 255) }),
        }));
    }

    private SecsMessage BuildS7F6()
    {
        var active = _recipes.GetActive();
        var body = active is null ? string.Empty : RecipeSecsSerializer.Serialize(active);
        return NewReply(7, 6, Item.L(new Item[]
        {
            Item.A(active?.Name ?? string.Empty),
            Item.A(body),
        }));
    }

    private SecsMessage BuildS7F4(SecsMessage primary)
    {
        // S7F3: L [PPID(A), LENGTH, PPBODY(...)]
        var items = primary.SecsItem?.Items ?? Array.Empty<Item>();
        var ppid = items.Length > 0 ? items[0].GetString() : string.Empty;
        var body = items.Length > 2 ? items[2].GetString() : string.Empty;

        if (!string.IsNullOrEmpty(ppid) && !string.IsNullOrEmpty(body))
        {
            var recipe = RecipeSecsSerializer.Deserialize(body, ppid);
            _recipes.Save(recipe);
            Log.Information("[SECS] 主机下发配方 {Name}（S7F3）", ppid);
        }
        return NewReply(7, 4, Item.L(new Item[] { Item.B(new byte[] { 0 }) }));
    }

    // ---- 发送 + Spooling ----

    private async Task SendAsyncSafe(SecsMessage msg)
    {
        if (_gem is null || _connection is null)
        {
            msg.Dispose();
            return;
        }

        if (_connection.State != ConnectionState.Selected)
        {
            lock (_spoolGate) _spool.Enqueue(msg); // 断链缓存（Spooling）
            return;
        }

        try
        {
            using (msg)
            {
                await _gem.SendAsync(msg, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[SECS] 发送 S{Stream}F{Function} 失败", msg.S, msg.F);
        }
    }

    private async Task FlushSpoolAsync()
    {
        List<SecsMessage> pending;
        lock (_spoolGate)
        {
            pending = _spool.ToList();
            _spool.Clear();
        }

        foreach (var msg in pending)
        {
            try
            {
                using (msg)
                {
                    await _gem!.SendAsync(msg, CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[SECS] 补发 S{Stream}F{Function} 失败", msg.S, msg.F);
            }
        }
    }

    private async Task StatePollLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        while (await timer.WaitForNextTickAsync(ct))
        {
            var state = ComputeCommState();
            if (state != _commState)
            {
                SetCommState(state);
                if (state == GemCommunicationState.Communicating)
                    await FlushSpoolAsync();
            }
        }
    }

    private GemCommunicationState ComputeCommState()
    {
        if (!_commEnabled) return GemCommunicationState.Disabled;
        return _connection?.State == ConnectionState.Selected
            ? GemCommunicationState.Communicating
            : GemCommunicationState.NotCommunicating;
    }

    private void SetCommState(GemCommunicationState state)
    {
        if (_commState == state) return;
        _commState = state;
        _events.GetEvent<GemCommunicationStateChangedEvent>().Publish(new GemCommunicationStateChangedEvent.Payload(state));
    }

    // ---- 与设备状态机/报警桥接 ----

    private void OnEquipmentStateChanged(EquipmentStateChangedEvent.Payload p)
    {
        // CEID 1001：设备状态变化
        ReportEvent(1001, new[] { new GemReportVariable(100, p.To.ToString()) });
    }

    private void OnAlarmChanged(AlarmChangedEvent.Payload p)
    {
        var alarm = p.Alarm;
        if (alarm.IsActive)
            RaiseAlarm(alarm.Code, alarm.Message);
        else
            ClearAlarm(alarm.Code, alarm.Message);
    }

    public void Dispose() => Stop();
}
