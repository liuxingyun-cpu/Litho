using Litho.Core.Equipment;
using Litho.Core.Events;
using Litho.Core.Motion;
using Litho.Core.Recipe;
using Litho.Core.SecsGem;
using Litho.Infrastructure.Equipment;
using Litho.Infrastructure.SecsGem;
using Prism.Events;
using Xunit;

namespace Litho.Tests;

public class GemEquipmentServiceTests
{
    [Fact]
    public void SetControlState_ChangesState_And_PublishesEvent()
    {
        var events = new EventAggregator();
        using var svc = new GemEquipmentService(new SecsGemConfiguration(), new StubEquipment(), new StubRecipes(), events);

        GemControlState? received = null;
        events.GetEvent<GemControlStateChangedEvent>().Subscribe(p => received = p.State);

        svc.SetControlState(GemControlState.OnlineRemote);

        Assert.Equal(GemControlState.OnlineRemote, svc.ControlState);
        Assert.Equal(GemControlState.OnlineRemote, received);
    }

    [Fact]
    public void Enable_And_Disable_Communication_ChangeState()
    {
        var events = new EventAggregator();
        using var svc = new GemEquipmentService(new SecsGemConfiguration(), new StubEquipment(), new StubRecipes(), events);

        // 初始：未使能（构造默认 Disabled）
        Assert.Equal(GemCommunicationState.Disabled, svc.CommunicationState);

        // 使能后：连接未建立 → NotCommunicating（未 Start，无 HSMS 连接）
        svc.EnableCommunication();
        Assert.Equal(GemCommunicationState.NotCommunicating, svc.CommunicationState);

        // 禁止 → Disabled
        svc.DisableCommunication();
        Assert.Equal(GemCommunicationState.Disabled, svc.CommunicationState);
    }

    [Fact]
    public void AcknowledgeAlarm_Publishes_AlarmChangedEvent_WithInactive()
    {
        var events = new EventAggregator();
        using var controller = new EquipmentController(new EquipmentStateMachine(), new StubMotion(), events);

        var received = new List<EquipmentAlarm>();
        events.GetEvent<AlarmChangedEvent>().Subscribe(p => received.Add(p.Alarm));

        // 进入 Error 触发报警（Idle --Start--> Running --Fault--> Error）
        Assert.True(controller.TryCommand(EquipmentCommand.Start));
        controller.Fault("测试故障");

        var raised = Assert.Single(received);
        Assert.True(raised.IsActive);
        Assert.Equal("测试故障", raised.Message);

        // 确认报警 → 应再次发布事件（IsActive=false），驱动 GEM S5F17 清除上报
        controller.AcknowledgeAlarm(raised.Id);

        var acked = received.Last();
        Assert.False(acked.IsActive);
        Assert.NotNull(acked.AcknowledgedAt);
    }

    // ---- 测试替身 ----

    private sealed class StubEquipment : IEquipmentController
    {
        public EquipmentState CurrentState => EquipmentState.Idle;
        public IReadOnlyList<EquipmentAlarm> Alarms => Array.Empty<EquipmentAlarm>();
        public IReadOnlyList<EquipmentCommand> GetAvailableCommands() => Array.Empty<EquipmentCommand>();
        public bool TryCommand(EquipmentCommand command) => true;
        public void Fault(string reason) { }
        public bool Reset() => true;
        public void AcknowledgeAlarm(Guid alarmId) { }
        public void StartWatchdog() { }
        public void StopWatchdog() { }
        public void Dispose() { }
    }

    private sealed class StubRecipes : IRecipeRepository
    {
        public IReadOnlyList<RecipeSummary> GetSummaries() => Array.Empty<RecipeSummary>();
        public IReadOnlyList<Recipe> GetHistory(string name) => Array.Empty<Recipe>();
        public Recipe? GetById(Guid id) => null;
        public Recipe? GetActive() => null;
        public Recipe Save(Recipe recipe) => recipe;
        public void Activate(Guid id) { }
        public void Delete(string name) { }
        public IReadOnlyList<RecipeAuditEntry> GetAuditLog() => Array.Empty<RecipeAuditEntry>();
    }

    private sealed class StubMotion : IMotionController
    {
        public int AxisCount => 13;
        public bool IsInitialized => false;
        public void Initialize() { }
        public void Shutdown() { }
        public void EnableAxis(int axis) { }
        public void DisableAxis(int axis) { }
        public void HomeAxis(int axis) { }
        public void MoveAbsolute(int axis, double position, MotionProfile profile) { }
        public void MoveVelocity(int axis, double velocity) { }
        public void Jog(int axis, double velocity, bool positive) { }
        public void Stop(int axis, bool decel) { }
        public void StopAll() { }
        public void LinearInterpolation(int[] axes, double[] targets, MotionProfile profile) { }
        public void CircularInterpolation(int[] axes, double[] center, double[] end, MotionProfile profile) { }
        public void SetFeedforward(int axis, FeedforwardConfig ff) { }
        public double GetCommandPosition(int axis) => 0;
        public double GetActualPosition(int axis) => 0;
        public double GetVelocity(int axis) => 0;
        public double GetFollowingError(int axis) => 0;
        public AxisState GetAxisState(int axis) => AxisState.Disabled;
        public void Dispose() { }
    }
}
