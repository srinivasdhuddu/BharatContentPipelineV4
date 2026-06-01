// ============================================================================
// FeedbackLoopProjector — Innovation 5.9bg
// ============================================================================
// 81ST FUSION. The FEEDBACK axis. Given a setpoint, an initial measured
// value, gain coefficients (kp, ki), a per-step decay/system response α
// ∈[0,1], and a horizon N, project a discrete PI-controller trajectory:
//
//   error_t = setpoint - y_t
//   integral_t = integral_{t-1} + error_t
//   u_t = kp * error_t + ki * integral_t          (control action)
//   y_{t+1} = α * y_t + (1 - α) * (y_t + u_t)
//
// Reports per-step trace, settling step (first t where |error| ≤ tol
// for the rest of the horizon), final error, and overshoot.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FeedbackStep(int Index, double Measured, double Error, double Integral, double Control);

public sealed record FeedbackReport(
    int Horizon,
    double Setpoint,
    double FinalMeasured,
    double FinalError,
    double Overshoot,
    int SettledAtStep,
    bool Settled,
    IReadOnlyList<FeedbackStep> Trace,
    string Reason);

public static class FeedbackLoopProjector
{
    private const string Ns = "VL.cog.feedback";

    public static FeedbackReport Project(
        double setpoint,
        double initialMeasured,
        double kp,
        double ki,
        double alpha,
        int horizon,
        double settleTolerance = 1e-3)
    {
        if (horizon < 1)
            throw new ArgumentOutOfRangeException(nameof(horizon), "Horizon must be >= 1.");
        if (alpha < 0 || alpha > 1)
            throw new ArgumentOutOfRangeException(nameof(alpha), "Alpha must be in [0,1].");
        if (!(settleTolerance > 0))
            throw new ArgumentOutOfRangeException(nameof(settleTolerance), "settleTolerance must be > 0.");

        var trace = new List<FeedbackStep>(horizon);
        double y = initialMeasured;
        double integral = 0;
        double maxOvershoot = 0;
        bool crossed = false;
        double sign0 = Math.Sign(setpoint - initialMeasured);

        for (int t = 0; t < horizon; t++)
        {
            double error = setpoint - y;
            integral += error;
            double u = kp * error + ki * integral;
            trace.Add(new FeedbackStep(t, y, error, integral, u));
            // detect overshoot relative to initial-side approach
            if (sign0 != 0)
            {
                double signNow = Math.Sign(setpoint - y);
                if (!crossed && signNow != 0 && signNow != sign0) crossed = true;
                if (crossed)
                    maxOvershoot = Math.Max(maxOvershoot, Math.Abs(setpoint - y));
            }
            y = alpha * y + (1 - alpha) * (y + u);
        }
        double finalError = setpoint - y;

        // Walk back from end to find the settle point.
        int settledAt = -1;
        for (int t = trace.Count - 1; t >= 0; t--)
        {
            if (Math.Abs(trace[t].Error) > settleTolerance)
            {
                settledAt = t + 1;
                break;
            }
        }
        if (settledAt < 0) settledAt = 0;
        bool settled = settledAt < trace.Count && Math.Abs(finalError) <= settleTolerance;

        string reason = $"{Ns}: PI controller over {horizon} step(s); finalError={finalError:E3}, overshoot={maxOvershoot:F3}, settledAt={settledAt}, settled={settled}.";
        return new FeedbackReport(horizon, setpoint, y, finalError, maxOvershoot, settledAt, settled, trace, reason);
    }
}
