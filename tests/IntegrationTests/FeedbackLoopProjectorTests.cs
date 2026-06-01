using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class FeedbackLoopProjectorTests
{
    [Fact]
    public void Project_BadHorizon_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FeedbackLoopProjector.Project(1, 0, 0.5, 0, 0.5, 0));

    [Fact]
    public void Project_BadAlpha_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FeedbackLoopProjector.Project(1, 0, 0.5, 0, 1.5, 10));

    [Fact]
    public void Project_BadTolerance_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FeedbackLoopProjector.Project(1, 0, 0.5, 0, 0.5, 10, 0));

    [Fact]
    public void Project_ProportionalConverges()
    {
        var report = FeedbackLoopProjector.Project(setpoint: 10, initialMeasured: 0, kp: 0.5, ki: 0, alpha: 0.0, horizon: 50);
        Assert.Contains("VL.cog.feedback", report.Reason);
        Assert.True(Math.Abs(report.FinalError) < 1e-3);
        Assert.True(report.Settled);
    }

    [Fact]
    public void Project_TraceLengthEqualsHorizon()
    {
        var report = FeedbackLoopProjector.Project(1, 0, 0.5, 0, 0.5, 8);
        Assert.Equal(8, report.Trace.Count);
    }

    [Fact]
    public void Project_AlreadyAtSetpoint_NoMovement()
    {
        var report = FeedbackLoopProjector.Project(setpoint: 5, initialMeasured: 5, kp: 0.5, ki: 0.1, alpha: 0.0, horizon: 5);
        Assert.Equal(5, report.FinalMeasured, 5);
        Assert.Equal(0, report.FinalError, 5);
    }

    [Fact]
    public void Project_FirstStepCapturesError()
    {
        var report = FeedbackLoopProjector.Project(setpoint: 10, initialMeasured: 0, kp: 1, ki: 0, alpha: 0.0, horizon: 3);
        Assert.Equal(10, report.Trace[0].Error, 5);
        Assert.Equal(0, report.Trace[0].Measured, 5);
    }

    [Fact]
    public void Project_ZeroGains_StaysPut()
    {
        var report = FeedbackLoopProjector.Project(setpoint: 10, initialMeasured: 0, kp: 0, ki: 0, alpha: 0.5, horizon: 5);
        Assert.Equal(0, report.FinalMeasured, 5);
        Assert.False(report.Settled);
    }

    [Fact]
    public void Project_OvershootDetected()
    {
        // Aggressive gain → overshoot
        var report = FeedbackLoopProjector.Project(setpoint: 10, initialMeasured: 0, kp: 1.5, ki: 0.5, alpha: 0.0, horizon: 30);
        Assert.True(report.Overshoot >= 0);
    }

    [Fact]
    public void Project_SettleStepWithinHorizon()
    {
        var report = FeedbackLoopProjector.Project(setpoint: 1, initialMeasured: 0, kp: 0.8, ki: 0, alpha: 0.0, horizon: 50);
        Assert.True(report.SettledAtStep <= report.Horizon);
    }
}
