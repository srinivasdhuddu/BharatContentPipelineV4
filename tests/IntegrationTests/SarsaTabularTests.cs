using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SarsaTabularTests
{
    [Fact]
    public void Run_LearnsTerminalReward_OnPolicy()
    {
        var traj = new List<SarsaTabular.Transition>();
        for (int i = 0; i < 200; i++)
            traj.Add(new SarsaTabular.Transition(State: 0, Action: 1, Reward: 1.0, NextState: 1, NextAction: 0, Terminal: true));
        var r = SarsaTabular.Run(2, 2, traj, alpha: 0.5, gamma: 0.9);
        Assert.Equal(1.0, r.Q[0][1], 6);
        Assert.Equal(1, r.GreedyPolicy[0]);
    }

    [Fact]
    public void Run_BootstrapsOnNextActionTaken()
    {
        // Set up: from state 0 take action 0 -> state 1, then take action 0 (whose Q is 0).
        // First, prime state 1 action 1 with positive Q via terminal updates.
        var traj = new List<SarsaTabular.Transition>();
        for (int i = 0; i < 300; i++)
        {
            traj.Add(new SarsaTabular.Transition(State: 1, Action: 1, Reward: 1.0, NextState: 1, NextAction: 1, Terminal: true));
            // Crucially we bootstrap on Q(1, 0) which stays 0, not max_a Q(1, .) = ~1.
            traj.Add(new SarsaTabular.Transition(State: 0, Action: 0, Reward: 0.0, NextState: 1, NextAction: 0, Terminal: false));
        }
        var r = SarsaTabular.Run(2, 2, traj, alpha: 0.3, gamma: 0.9);
        // SARSA target uses Q(1, 0) which is 0, so Q(0, 0) should remain near 0.
        Assert.True(Math.Abs(r.Q[0][0]) < 1e-6);
        Assert.Equal(1.0, r.Q[1][1], 3);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SarsaTabular.Run(0, 2, Array.Empty<SarsaTabular.Transition>(), 0.1, 0.9));
        Assert.Throws<ArgumentOutOfRangeException>(() => SarsaTabular.Run(2, 2, Array.Empty<SarsaTabular.Transition>(), alpha: 0, gamma: 0.9));
        Assert.Throws<ArgumentOutOfRangeException>(() => SarsaTabular.Run(2, 2, Array.Empty<SarsaTabular.Transition>(), alpha: 0.1, gamma: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SarsaTabular.Run(2, 2,
            new[] { new SarsaTabular.Transition(0, 0, 0, 5, 0, false) }, 0.1, 0.9));
        // Non-terminal with bad NextAction.
        Assert.Throws<ArgumentOutOfRangeException>(() => SarsaTabular.Run(2, 2,
            new[] { new SarsaTabular.Transition(0, 0, 0, 1, 5, false) }, 0.1, 0.9));
    }
}
