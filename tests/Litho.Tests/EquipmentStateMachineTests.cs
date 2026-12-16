using Litho.Core.Equipment;
using Xunit;

namespace Litho.Tests;

public class EquipmentStateMachineTests
{
    [Fact]
    public void Idle_To_Running_On_Start()
    {
        var sm = new EquipmentStateMachine();
        Assert.Equal(EquipmentState.Idle, sm.CurrentState);

        Assert.True(sm.TryTransition(EquipmentCommand.Start));
        Assert.Equal(EquipmentState.Running, sm.CurrentState);
    }

    [Fact]
    public void IllegalTransition_ReturnsFalse_And_KeepsState()
    {
        var sm = new EquipmentStateMachine();

        Assert.False(sm.TryTransition(EquipmentCommand.Pause));   // Idle 下不允许 Pause
        Assert.False(sm.TryTransition(EquipmentCommand.Reset));   // Idle 下不允许 Reset
        Assert.False(sm.TryTransition(EquipmentCommand.Resume));  // Idle 下不允许 Resume
        Assert.Equal(EquipmentState.Idle, sm.CurrentState);
    }

    [Fact]
    public void Running_Can_Pause_Resume_And_Fault_Reset()
    {
        var sm = new EquipmentStateMachine();
        sm.TryTransition(EquipmentCommand.Start);

        Assert.True(sm.TryTransition(EquipmentCommand.Pause));
        Assert.Equal(EquipmentState.Pause, sm.CurrentState);

        Assert.True(sm.TryTransition(EquipmentCommand.Resume));
        Assert.Equal(EquipmentState.Running, sm.CurrentState);

        Assert.True(sm.TryTransition(EquipmentCommand.Fault));
        Assert.Equal(EquipmentState.Error, sm.CurrentState);

        Assert.True(sm.TryTransition(EquipmentCommand.Reset));
        Assert.Equal(EquipmentState.Idle, sm.CurrentState);
    }

    [Fact]
    public void Error_Only_Resets_To_Idle()
    {
        var sm = new EquipmentStateMachine();
        sm.TryTransition(EquipmentCommand.Start);
        sm.TryTransition(EquipmentCommand.Fault);
        Assert.Equal(EquipmentState.Error, sm.CurrentState);

        Assert.False(sm.TryTransition(EquipmentCommand.Start));   // Error 下不能直接 Start
        Assert.False(sm.TryTransition(EquipmentCommand.Pause));

        Assert.True(sm.TryTransition(EquipmentCommand.Reset));
        Assert.Equal(EquipmentState.Idle, sm.CurrentState);
    }

    [Fact]
    public void StateChanged_Event_Fires()
    {
        var sm = new EquipmentStateMachine();
        EquipmentStateChangedEventArgs? args = null;
        sm.StateChanged += (_, e) => args = e;

        sm.TryTransition(EquipmentCommand.Start);

        Assert.NotNull(args);
        Assert.Equal(EquipmentState.Idle, args!.From);
        Assert.Equal(EquipmentState.Running, args.To);
        Assert.Equal(EquipmentCommand.Start, args.Command);
    }
}
