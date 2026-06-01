using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class QLearningTabularTests
{
    [Fact]
    public void Run_LearnsTerminalReward()
    {
        // 2 states, 2 actions; from state 0, action 1 -> terminal state 1 with reward +1.
        var traj = new List<QLearningTabular.Transition>();
        for (int i = 0; i < 200; i++)
        {
            traj.Add(new QLearningTabular.Transition(State: 0, Action: 1, Reward: 1.0, NextState: 1, Terminal: true));
            traj.Add(new QLearningTabular.Transition(State: 0, Action: 0, Reward: 0.0, NextState: 0, Terminal: false));
        }
        var r = QLearningTabular.Run(states: 2, actions: 2, traj, alpha: 0.5, gamma: 0.9);
        Assert.True(r.Q[0][1] > r.Q[0][0]);
        Assert.Equal(1, r.GreedyPolicy[0]);
        Assert.Equal(1.0, r.Q[0][1], 6); // Q converges to terminal reward.
    }

    [Fact]
    public void Run_GammaPropagatesViaMaxBootstrap()
    {
        // Off-policy: even if we never visit the rewarding move from state 1, the bootstrap
        // through max_a Q(s', a) should propagate value backward.
        // State 1 has action 1 -> terminal (state 1 is treated as next here too) with reward 1.
        var traj = new List<QLearningTabular.Transition>();
        for (int i = 0; i < 300; i++)
        {
            traj.Add(new QLearningTabular.Transition(State: 1, Action: 1, Reward: 1.0, NextState: 1, Terminal: true));
            traj.Add(new QLearningTabular.Transition(State: 0, Action: 1, Reward: 0.0, NextState: 1, Terminal: false));
        }
        var r = QLearningTabular.Run(2, 2, traj, alpha: 0.3, gamma: 0.9);
        // Q(0,1) should approach 0 + 0.9 * Q(1,1) = 0.9
        Assert.Equal(0.9, r.Q[0][1], 3);
    }

    [Fact]
    public void Run_NoTransitions_ReturnsZeroQ()
    {
        var r = QLearningTabular.Run(3, 2, Array.Empty<QLearningTabular.Transition>(), alpha: 0.1, gamma: 0.9);
        for (int s = 0; s < 3; s++) for (int a = 0; a < 2; a++) Assert.Equal(0.0, r.Q[s][a]);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QLearningTabular.Run(0, 2, Array.Empty<QLearningTabular.Transition>(), 0.1, 0.9));
        Assert.Throws<ArgumentOutOfRangeException>(() => QLearningTabular.Run(2, 0, Array.Empty<QLearningTabular.Transition>(), 0.1, 0.9));
        Assert.Throws<ArgumentOutOfRangeException>(() => QLearningTabular.Run(2, 2, Array.Empty<QLearningTabular.Transition>(), alpha: 0, gamma: 0.9));
        Assert.Throws<ArgumentOutOfRangeException>(() => QLearningTabular.Run(2, 2, Array.Empty<QLearningTabular.Transition>(), alpha: 1.1, gamma: 0.9));
        Assert.Throws<ArgumentOutOfRangeException>(() => QLearningTabular.Run(2, 2, Array.Empty<QLearningTabular.Transition>(), alpha: 0.1, gamma: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => QLearningTabular.Run(2, 2,
            new[] { new QLearningTabular.Transition(5, 0, 0, 0, false) }, 0.1, 0.9));
    }
}
