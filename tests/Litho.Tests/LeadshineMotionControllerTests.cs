using Litho.Core.Motion;
using Litho.Motion.Leadshine;
using Prism.Events;
using Xunit;

namespace Litho.Tests;

public class LeadshineMotionControllerTests
{
    private static LeadshineMotionController NewController(int axes, out SimulatedLeadshineSdk sdk)
    {
        sdk = new SimulatedLeadshineSdk();
        return new LeadshineMotionController(
            new EventAggregator(),
            EquipmentConfiguration.CreateDefault(axes),
            sdk,
            new LeadshineConnectionOptions { AxisCount = axes });
    }

    [Fact]
    public void MapState_MapsStatus_ToAxisState()
    {
        Assert.Equal(AxisState.Disabled, LeadshineMotionController.MapState(
            new LeadshineAxisStatus(false, false, true, false, false, false, false)));
        Assert.Equal(AxisState.Error, LeadshineMotionController.MapState(
            new LeadshineAxisStatus(true, false, false, true, false, false, false)));
        Assert.Equal(AxisState.StandStill, LeadshineMotionController.MapState(
            new LeadshineAxisStatus(true, false, true, false, false, false, false)));
        Assert.Equal(AxisState.Moving, LeadshineMotionController.MapState(
            new LeadshineAxisStatus(true, true, false, false, false, false, false)));
    }

    [Fact]
    public void Initialize_SetsReady_And_ReportsAxisCount()
    {
        using var ctrl = NewController(5, out _);

        Assert.False(ctrl.IsInitialized);
        ctrl.Initialize();
        Assert.True(ctrl.IsInitialized);
        Assert.Equal(5, ctrl.AxisCount);

        ctrl.Shutdown();
        Assert.False(ctrl.IsInitialized);
    }

    [Fact]
    public void MoveAbsolute_ForwardsToSdk_And_ReadsCommandPosition()
    {
        using var ctrl = NewController(3, out _);
        ctrl.Initialize();

        ctrl.MoveAbsolute(0, 10.0, new MotionProfile { Velocity = 100, Acceleration = 500, Deceleration = 500 });

        Assert.Equal(10.0, ctrl.GetCommandPosition(0), 3);
    }

    [Fact]
    public void EnableAxis_ChangesState_ToStandStill()
    {
        using var ctrl = NewController(2, out _);
        ctrl.Initialize();

        Assert.Equal(AxisState.Disabled, ctrl.GetAxisState(0));

        ctrl.EnableAxis(0);
        Assert.Equal(AxisState.StandStill, ctrl.GetAxisState(0));

        ctrl.DisableAxis(0);
        Assert.Equal(AxisState.Disabled, ctrl.GetAxisState(0));
    }

    [Fact]
    public void MoveAbsolute_Moving_Then_Standstill()
    {
        using var ctrl = NewController(1, out _);
        ctrl.Initialize();
        ctrl.EnableAxis(0);

        ctrl.MoveAbsolute(0, 100.0, new MotionProfile { Velocity = 100, Acceleration = 500 });
        Assert.Equal(AxisState.Moving, ctrl.GetAxisState(0));

        // 反复读取推进模拟位置，直到到位
        for (int i = 0; i < 1000 && ctrl.GetAxisState(0) != AxisState.StandStill; i++) { }

        Assert.Equal(AxisState.StandStill, ctrl.GetAxisState(0));
        Assert.Equal(100.0, ctrl.GetActualPosition(0), 3);
    }

    [Fact]
    public void Command_WithoutInitialize_Throws()
    {
        using var ctrl = NewController(3, out _);

        Assert.Throws<InvalidOperationException>(
            () => ctrl.MoveAbsolute(0, 1.0, new MotionProfile()));
    }
}
