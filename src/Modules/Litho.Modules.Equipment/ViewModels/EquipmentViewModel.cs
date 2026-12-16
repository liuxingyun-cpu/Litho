using System.Collections.ObjectModel;
using System.Windows.Media;
using Litho.Core.Equipment;
using Litho.Core.Events;
using Litho.Core.Recipe;
using Prism.Commands;
using Prism.Events;
using Prism.Mvvm;

namespace Litho.Modules.Equipment.ViewModels;

public class EquipmentViewModel : BindableBase
{
    private readonly IEquipmentController _equipment;
    private readonly IRecipeRepository _recipes;

    private EquipmentState _state = EquipmentState.Idle;
    private string _currentState = EquipmentState.Idle.ToString();
    private Brush _stateBrush = Brushes.Gray;
    private string _statusMessage = "就绪";
    private string _newRecipeName = "DefaultRecipe";
    private string _author = "operator";
    private RecipeSummary? _selectedSummary;
    private string _selectedRecipeInfo = string.Empty;

    public string CurrentState { get => _currentState; private set => SetProperty(ref _currentState, value); }
    public Brush StateBrush { get => _stateBrush; private set => SetProperty(ref _stateBrush, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string NewRecipeName { get => _newRecipeName; set => SetProperty(ref _newRecipeName, value); }
    public string Author { get => _author; set => SetProperty(ref _author, value); }
    public string SelectedRecipeInfo { get => _selectedRecipeInfo; private set => SetProperty(ref _selectedRecipeInfo, value); }

    public ObservableCollection<EquipmentAlarm> Alarms { get; } = new();
    public ObservableCollection<RecipeSummary> RecipeSummaries { get; } = new();
    public ObservableCollection<RecipeParameter> SelectedParameters { get; } = new();
    public ObservableCollection<RecipeAuditEntry> AuditLog { get; } = new();

    public RecipeSummary? SelectedSummary
    {
        get => _selectedSummary;
        set { if (SetProperty(ref _selectedSummary, value)) OnSelectedSummaryChanged(); }
    }

    public DelegateCommand StartCommand { get; }
    public DelegateCommand PauseCommand { get; }
    public DelegateCommand ResumeCommand { get; }
    public DelegateCommand CompleteCommand { get; }
    public DelegateCommand AbortCommand { get; }
    public DelegateCommand FaultCommand { get; }
    public DelegateCommand ResetCommand { get; }

    public DelegateCommand<EquipmentAlarm> AcknowledgeCommand { get; }

    public DelegateCommand NewRecipeCommand { get; }
    public DelegateCommand NewVersionCommand { get; }
    public DelegateCommand ActivateCommand { get; }
    public DelegateCommand DeleteCommand { get; }

    public EquipmentViewModel(IEquipmentController equipment, IRecipeRepository recipes, IEventAggregator events)
    {
        _equipment = equipment;
        _recipes = recipes;

        StartCommand = new DelegateCommand(() => Do(EquipmentCommand.Start), () => Can(EquipmentCommand.Start));
        PauseCommand = new DelegateCommand(() => Do(EquipmentCommand.Pause), () => Can(EquipmentCommand.Pause));
        ResumeCommand = new DelegateCommand(() => Do(EquipmentCommand.Resume), () => Can(EquipmentCommand.Resume));
        CompleteCommand = new DelegateCommand(() => Do(EquipmentCommand.Complete), () => Can(EquipmentCommand.Complete));
        AbortCommand = new DelegateCommand(() => Do(EquipmentCommand.Abort), () => Can(EquipmentCommand.Abort));
        FaultCommand = new DelegateCommand(() => _equipment.Fault("手动触发故障"), () => Can(EquipmentCommand.Fault));
        ResetCommand = new DelegateCommand(DoReset, () => _state == EquipmentState.Error);

        AcknowledgeCommand = new DelegateCommand<EquipmentAlarm>(a =>
        {
            _equipment.AcknowledgeAlarm(a.Id);
            RefreshAlarms();
            StatusMessage = $"已确认报警 #{a.Code}";
        });

        NewRecipeCommand = new DelegateCommand(NewRecipe);
        NewVersionCommand = new DelegateCommand(NewVersion, () => SelectedSummary is not null);
        ActivateCommand = new DelegateCommand(Activate, () => SelectedSummary is not null);
        DeleteCommand = new DelegateCommand(Delete, () => SelectedSummary is not null);

        events.GetEvent<EquipmentStateChangedEvent>().Subscribe(OnStateChanged, ThreadOption.UIThread);
        events.GetEvent<AlarmChangedEvent>().Subscribe(_ => RefreshAlarms(), ThreadOption.UIThread);

        _equipment.StartWatchdog();
        UpdateStateUi(_equipment.CurrentState);
        RefreshAll();
    }

    private bool Can(EquipmentCommand cmd) => _equipment.GetAvailableCommands().Contains(cmd);

    private void Do(EquipmentCommand cmd)
    {
        StatusMessage = _equipment.TryCommand(cmd)
            ? $"已执行 {cmd}"
            : $"非法转换：{cmd}（当前 {_equipment.CurrentState}）";
    }

    private void DoReset()
    {
        StatusMessage = _equipment.Reset()
            ? "复位成功"
            : "复位失败：存在未确认的报警，请先确认所有报警";
    }

    private void OnStateChanged(EquipmentStateChangedEvent.Payload p)
    {
        UpdateStateUi(p.To);
        StatusMessage = $"状态：{p.From} → {p.To}（{p.Command}）";
    }

    private void UpdateStateUi(EquipmentState state)
    {
        _state = state;
        CurrentState = state.ToString();
        StateBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(state switch
        {
            EquipmentState.Idle => "#2E7D32",
            EquipmentState.Running => "#1565C0",
            EquipmentState.Pause => "#F9A825",
            EquipmentState.Error => "#C62828",
            _ => "#616161",
        }));

        StartCommand.RaiseCanExecuteChanged();
        PauseCommand.RaiseCanExecuteChanged();
        ResumeCommand.RaiseCanExecuteChanged();
        CompleteCommand.RaiseCanExecuteChanged();
        AbortCommand.RaiseCanExecuteChanged();
        FaultCommand.RaiseCanExecuteChanged();
        ResetCommand.RaiseCanExecuteChanged();
    }

    private void RefreshAlarms()
    {
        Alarms.Clear();
        foreach (var a in _equipment.Alarms) Alarms.Add(a);
    }

    private void RefreshAll()
    {
        RefreshRecipes();
        RefreshAudit();
    }

    private void RefreshRecipes()
    {
        var prev = SelectedSummary?.Name;
        RecipeSummaries.Clear();
        foreach (var s in _recipes.GetSummaries()) RecipeSummaries.Add(s);

        SelectedSummary = prev is not null
            ? RecipeSummaries.FirstOrDefault(s => s.Name == prev) ?? RecipeSummaries.FirstOrDefault()
            : RecipeSummaries.FirstOrDefault();
    }

    private void RefreshAudit()
    {
        AuditLog.Clear();
        foreach (var e in _recipes.GetAuditLog()) AuditLog.Add(e);
    }

    private void OnSelectedSummaryChanged()
    {
        SelectedParameters.Clear();
        if (SelectedSummary is null)
        {
            SelectedRecipeInfo = string.Empty;
            return;
        }

        var latest = _recipes.GetHistory(SelectedSummary.Name).FirstOrDefault();
        if (latest is not null)
        {
            foreach (var p in latest.Parameters)
                SelectedParameters.Add(new RecipeParameter
                {
                    Group = p.Group,
                    Key = p.Key,
                    Value = p.Value,
                    Unit = p.Unit,
                    Description = p.Description,
                });

            SelectedRecipeInfo =
                $"最新版本 v{latest.Version} · 作者 {latest.Author} · {latest.CreatedAt:yyyy-MM-dd HH:mm:ss}\n" +
                $"SHA256: {latest.ContentHash}";
        }

        NewVersionCommand.RaiseCanExecuteChanged();
        ActivateCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
    }

    private void NewRecipe()
    {
        if (string.IsNullOrWhiteSpace(NewRecipeName))
        {
            StatusMessage = "请输入配方名称";
            return;
        }

        _recipes.Save(new Recipe
        {
            Name = NewRecipeName.Trim(),
            Author = Author,
            Description = "新建配方",
            Parameters = CreateDefaultParameters(),
        });
        StatusMessage = $"已创建配方 {NewRecipeName} v1";
        RefreshAll();
    }

    private void NewVersion()
    {
        if (SelectedSummary is null) return;

        _recipes.Save(new Recipe
        {
            Name = SelectedSummary.Name,
            Author = Author,
            Description = "另存新版本",
            Parameters = SelectedParameters.ToList(),
        });
        StatusMessage = $"已为 {SelectedSummary.Name} 保存新版本";
        RefreshAll();
    }

    private void Activate()
    {
        if (SelectedSummary is null) return;

        var latest = _recipes.GetHistory(SelectedSummary.Name).FirstOrDefault();
        if (latest is not null)
        {
            _recipes.Activate(latest.Id);
            StatusMessage = $"已激活 {SelectedSummary.Name} v{latest.Version}";
            RefreshAll();
        }
    }

    private void Delete()
    {
        if (SelectedSummary is null) return;

        _recipes.Delete(SelectedSummary.Name);
        StatusMessage = $"已删除配方 {SelectedSummary.Name}";
        RefreshAll();
    }

    private static List<RecipeParameter> CreateDefaultParameters() => new()
    {
        new() { Group = "Motion", Key = "StageVelocity", Value = "100", Unit = "mm/s", Description = "工件台速度" },
        new() { Group = "Motion", Key = "StageAcceleration", Value = "500", Unit = "mm/s²", Description = "工件台加速度" },
        new() { Group = "Motion", Key = "StageJerk", Value = "5000", Unit = "mm/s³", Description = "工件台加加速度" },
        new() { Group = "Motion", Key = "FocusOffset", Value = "0.0", Unit = "um", Description = "聚焦偏移" },
        new() { Group = "Process", Key = "ExposureTime", Value = "200", Unit = "ms", Description = "曝光时间" },
        new() { Group = "Process", Key = "ExposureDose", Value = "30", Unit = "mJ/cm²", Description = "曝光剂量" },
        new() { Group = "Process", Key = "AlignmentMode", Value = "Fine", Unit = "", Description = "对准模式" },
    };
}
