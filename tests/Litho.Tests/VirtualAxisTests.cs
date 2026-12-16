using Litho.Core.Motion;
using Litho.Infrastructure.Motion;
using Xunit;

namespace Litho.Tests;

public class VirtualAxisTests
{
    private static MotionProfile DefaultProfile() => new()
    {
        Velocity = 100.0,
        Acceleration = 500.0,
        Deceleration = 500.0,
    };

    [Fact]
    public void MoveTo_ReachesTarget()
    {
        var axis = new VirtualAxis(0, "Axis1");
        axis.Enable();
        axis.MoveTo(100.0, DefaultProfile());

        const double dt = 0.001;
        for (int i = 0; i < 5000; i++)
        {
            axis.Update(dt);
            if (axis.State == AxisState.StandStill) break;
        }

        Assert.Equal(AxisState.StandStill, axis.State);
        Assert.Equal(100.0, axis.CommandPosition, 6);
    }

    [Fact]
    public void Feedforward_ReducesFollowingError()
    {
        double errorNoFf = RunMoveAndGetMaxError(0.0, 0.0);
        double errorWithFf = RunMoveAndGetMaxError(0.95, 0.4);

        Assert.True(
            errorWithFf < errorNoFf * 0.5,
            $"前馈应显著降低跟随误差: 无前馈={errorNoFf:F4}mm, 有前馈={errorWithFf:F4}mm");
    }

    private static double RunMoveAndGetMaxError(double kffV, double kffA)
    {
        var axis = new VirtualAxis(0, "Axis1");
        axis.Enable();
        axis.SetFeedforward(new FeedforwardConfig { VelocityFeedforward = kffV, AccelerationFeedforward = kffA });
        axis.MoveTo(100.0, DefaultProfile());

        double maxError = 0;
        const double dt = 0.001;
        for (int i = 0; i < 5000; i++)
        {
            axis.Update(dt);
            maxError = Math.Max(maxError, Math.Abs(axis.FollowingError));
            if (axis.State == AxisState.StandStill) break;
        }

        return maxError;
    }
}
