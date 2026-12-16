using Litho.Core.Equipment;
using Litho.Core.Events;
using Litho.Core.Motion;
using Litho.Core.Recipe;
using Litho.Infrastructure.Equipment;
using Litho.Infrastructure.Persistence;
using Litho.Infrastructure.SecsGem;
using Prism.Events;
using Xunit;

namespace Litho.Tests;

/// <summary>跨模块集成测试：状态机 ↔ 运动 ↔ 报警 ↔ SECS/GEM 桥接、Recipe 全链路。</summary>
public class IntegrationTests
{
    [Fact]
    public void EquipmentLifecycle_ErrorStopsAll_AlarmThenReset()
    {
        var events = new EventAggregator();
        var motion = new RecordingMotion();
        using var controller = new EquipmentController(new EquipmentStateMachine(), motion, events);

        // Idle → Running
        Assert.True(controller.TryCommand(EquipmentCommand.Start));
        Assert.Equal(EquipmentState.Running, controller.CurrentState);

        // Running → Fault → Error：安全停止所有轴 + 产生报警
        controller.Fault("集成测试故障");
        Assert.Equal(EquipmentState.Error, controller.CurrentState);
        Assert.Equal(1, motion.StopAllCount);      // 故障联动：StopAll 被调用
        Assert.Single(controller.Alarms);           // 报警产生
        Assert.True(controller.Alarms[0].IsActive);

        // 存在活动报警时 Reset 被守卫拦截
        Assert.False(controller.Reset());
        Assert.Equal(EquipmentState.Error, controller.CurrentState);

        // 确认报警 → Reset 成功回到 Idle
        controller.AcknowledgeAlarm(controller.Alarms[0].Id);
        Assert.False(controller.Alarms[0].IsActive);
        Assert.True(controller.Reset());
        Assert.Equal(EquipmentState.Idle, controller.CurrentState);
    }

    [Fact]
    public void StateChange_PublishesEvent_ForSecsGemBridge()
    {
        var events = new EventAggregator();
        using var controller = new EquipmentController(new EquipmentStateMachine(), new RecordingMotion(), events);

        var transitions = new List<EquipmentStateChangedEvent.Payload>();
        events.GetEvent<EquipmentStateChangedEvent>().Subscribe(p => transitions.Add(p));

        controller.TryCommand(EquipmentCommand.Start);
        controller.TryCommand(EquipmentCommand.Pause);

        Assert.Equal(2, transitions.Count);
        Assert.Equal(EquipmentState.Idle, transitions[0].From);
        Assert.Equal(EquipmentState.Running, transitions[0].To);
        Assert.Equal(EquipmentCommand.Start, transitions[0].Command);
        Assert.Equal(EquipmentState.Running, transitions[1].From);
        Assert.Equal(EquipmentState.Pause, transitions[1].To);
    }

    [Fact]
    public void RecipeFullChain_Save_Activate_Serialize_Deserialize()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"litho_integ_{Guid.NewGuid():N}.db");
        try
        {
            var repo = new SqliteRecipeRepository(dbPath);
            var saved = repo.Save(new Recipe
            {
                Name = "IntegrationRecipe",
                Author = "tester",
                Parameters = new List<RecipeParameter>
                {
                    new() { Group = "Motion", Key = "StageVelocity", Value = "120", Unit = "mm/s" },
                    new() { Group = "Process", Key = "ExposureTime", Value = "220", Unit = "ms" },
                },
            });
            repo.Activate(saved.Id);

            var active = repo.GetActive();
            Assert.NotNull(active);
            Assert.Equal("IntegrationRecipe", active!.Name);

            // 通过 S7 序列化往返（模拟主机下载/上传配方）
            var body = RecipeSecsSerializer.Serialize(active);
            var round = RecipeSecsSerializer.Deserialize(body, active.Name);

            Assert.Equal(active.Name, round.Name);
            Assert.Equal(active.Parameters.Count, round.Parameters.Count);
            Assert.Equal("120", round.Parameters.Single(p => p.Key == "StageVelocity").Value);
            Assert.Equal("Motion", round.Parameters.Single(p => p.Key == "StageVelocity").Group);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    // ---- 记录 StopAll 调用的运动替身 ----

    private sealed class RecordingMotion : IMotionController
    {
        public int StopAllCount { get; private set; }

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
        public void StopAll() => StopAllCount++;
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
