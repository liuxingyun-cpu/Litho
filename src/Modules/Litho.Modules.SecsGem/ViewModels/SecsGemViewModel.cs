using System.Collections.ObjectModel;
using System.Windows.Media;
using Litho.Core.Events;
using Litho.Core.SecsGem;
using Prism.Commands;
using Prism.Events;
using Prism.Mvvm;

namespace Litho.Modules.SecsGem.ViewModels;

/// <summary>SECS/GEM 面板：HSMS 连接 + E30 控制状态 + E5 报文日志。</summary>
public class SecsGemViewModel : BindableBase
{
    private const int MaxLogEntries = 500;

    private readonly ISecsGemService _secs;

    private string _communicationState = GemCommunicationState.Disabled.ToString();
    private string _controlState = GemControlState.Offline.ToString();
    private Brush _commBrush = Brushes.Gray;
    private Brush _controlBrush = Brushes.Gray;
    private bool _isStarted;
    private string _statusMessage = "未启动";
    private string _configSummary = string.Empty;

    public string CommunicationState { get => _communicationState; private set => SetProperty(ref _communicationState, value); }
    public string ControlState { get => _controlState; private set => SetProperty(ref _controlState, value); }
    public Brush CommBrush { get => _commBrush; private set => SetProperty(ref _commBrush, value); }
    public Brush ControlBrush { get => _controlBrush; private set => SetProperty(ref _controlBrush, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string ConfigSummary { get => _configSummary; private set => SetProperty(ref _configSummary, value); }

    public bool IsStarted
    {
        get => _isStarted;
        private set
        {
            if (SetProperty(ref _isStarted, value))
            {
                StartCommand.RaiseCanExecuteChanged();
                StopCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public ObservableCollection<SecsGemMessageLogEntry> MessageLog { get; } = new();

    public DelegateCommand StartCommand { get; }
    public DelegateCommand StopCommand { get; }
    public DelegateCommand EnableCommCommand { get; }
    public DelegateCommand DisableCommCommand { get; }
    public DelegateCommand SetOfflineCommand { get; }
    public DelegateCommand SetOnlineLocalCommand { get; }
    public DelegateCommand SetOnlineRemoteCommand { get; }
    public DelegateCommand ClearLogCommand { get; }

    public SecsGemViewModel(ISecsGemService secs, SecsGemConfiguration config, IEventAggregator events)
    {
        _secs = secs;

        StartCommand = new DelegateCommand(Start, () => !IsStarted);
        StopCommand = new DelegateCommand(Stop, () => IsStarted);
        EnableCommCommand = new DelegateCommand(() => { _secs.EnableCommunication(); StatusMessage = "通信已使能（允许 S1F13）"; });
        DisableCommCommand = new DelegateCommand(() => { _secs.DisableCommunication(); StatusMessage = "通信已禁止"; });
        SetOfflineCommand = new DelegateCommand(() => { _secs.SetControlState(GemControlState.Offline); StatusMessage = "已切换 OFFLINE"; });
        SetOnlineLocalCommand = new DelegateCommand(() => { _secs.SetControlState(GemControlState.OnlineLocal); StatusMessage = "已切换 ONLINE-LOCAL"; });
        SetOnlineRemoteCommand = new DelegateCommand(() => { _secs.SetControlState(GemControlState.OnlineRemote); StatusMessage = "已切换 ONLINE-REMOTE"; });
        ClearLogCommand = new DelegateCommand(() => MessageLog.Clear());

        events.GetEvent<GemCommunicationStateChangedEvent>().Subscribe(OnCommStateChanged, ThreadOption.UIThread);
        events.GetEvent<GemControlStateChangedEvent>().Subscribe(OnControlStateChanged, ThreadOption.UIThread);
        events.GetEvent<SecsGemMessageLoggedEvent>().Subscribe(OnMessageLogged, ThreadOption.UIThread);

        ConfigSummary =
            $"{config.ModelType} / 软件版本 {config.SoftwareRevision}\n" +
            $"{(config.IsActive ? "主动连接（Host）" : "被动监听（Equipment）")} {config.IpAddress}:{config.Port} · DeviceId={config.DeviceId}";

        UpdateCommStateUi(secs.CommunicationState);
        UpdateControlStateUi(secs.ControlState);
        IsStarted = secs.IsStarted;
    }

    private void Start()
    {
        _secs.Start();
        IsStarted = true;
        StatusMessage = "GEM 服务已启动";
    }

    private void Stop()
    {
        _secs.Stop();
        IsStarted = false;
        StatusMessage = "GEM 服务已停止";
    }

    private void OnCommStateChanged(GemCommunicationStateChangedEvent.Payload p) => UpdateCommStateUi(p.State);

    private void OnControlStateChanged(GemControlStateChangedEvent.Payload p) => UpdateControlStateUi(p.State);

    private void UpdateCommStateUi(GemCommunicationState state)
    {
        CommunicationState = state.ToString();
        CommBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(state switch
        {
            GemCommunicationState.Communicating => "#2E7D32",
            GemCommunicationState.NotCommunicating => "#F9A825",
            GemCommunicationState.Enabled => "#1565C0",
            _ => "#616161",
        }));
    }

    private void UpdateControlStateUi(GemControlState state)
    {
        ControlState = state.ToString();
        ControlBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(state switch
        {
            GemControlState.OnlineRemote => "#1565C0",
            GemControlState.OnlineLocal => "#2E7D32",
            _ => "#616161",
        }));
    }

    private void OnMessageLogged(SecsGemMessageLogEntry entry)
    {
        MessageLog.Add(entry);
        while (MessageLog.Count > MaxLogEntries)
            MessageLog.RemoveAt(0);
    }
}
