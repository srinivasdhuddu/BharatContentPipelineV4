// BCOS-D7 — RealParallaxLipSyncPolicy facts.
//
// Locks:
//   1. No voice           → Skip   (no-voice)
//   2. No character       → Skip   (no-character)
//   3. Unhealthy client   → Refuse (client-unhealthy)         ← never silent
//   4. All present + healthy → Apply (visemes-sidecar)
//   5. ShotId echoed in every Reason
//   6. Same input → same outcome (pure-static determinism)
//   7. Reason always Ns-prefixed VL.cog.dir.lipsync.realparallax

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class RealParallaxLipSyncPolicyTests
{
    private const string Ns = "VL.cog.dir.lipsync.realparallax";

    private static LipSyncPolicyInput Make(
        bool voice = true, bool character = true, bool healthy = true,
        string shotId = "S1-b2-temple") =>
        new(VoicePresent: voice, CharacterPresent: character,
            LipSyncClientHealthy: healthy, ShotId: shotId);

    [Fact]
    public void NoVoice_Skips_Silently_NotFailure()
    {
        var o = RealParallaxLipSyncPolicy.Decide(Make(voice: false));
        o.Decision.Should().Be(LipSyncDecision.Skip);
        o.Reason.Should().Be($"{Ns}|skip:no-voice:S1-b2-temple");
    }

    [Fact]
    public void NoCharacter_Skips_Silently_NotFailure()
    {
        var o = RealParallaxLipSyncPolicy.Decide(Make(character: false));
        o.Decision.Should().Be(LipSyncDecision.Skip);
        o.Reason.Should().Be($"{Ns}|skip:no-character:S1-b2-temple");
    }

    [Fact]
    public void UnhealthyClient_Refuses_Loudly_NoSilentFalseFlag()
    {
        var o = RealParallaxLipSyncPolicy.Decide(Make(healthy: false));
        o.Decision.Should().Be(LipSyncDecision.Refuse);
        o.Reason.Should().Be($"{Ns}|refuse:client-unhealthy:S1-b2-temple");
    }

    [Fact]
    public void AllPresent_AndHealthy_Applies_VisemesSidecar()
    {
        var o = RealParallaxLipSyncPolicy.Decide(Make());
        o.Decision.Should().Be(LipSyncDecision.Apply);
        o.Reason.Should().Be($"{Ns}|apply:visemes-sidecar:S1-b2-temple");
    }

    [Fact]
    public void Refuse_Precedes_Skip_When_BothApply_BecauseSkipChecksRunFirst()
    {
        // Charter intent: input shape decides branch order. Missing voice is a
        // by-design absence (skip) and is reported BEFORE health is even probed,
        // so a Tier-B shot without voice never produces a noisy client-unhealthy
        // refusal. This locks branch ordering.
        var o = RealParallaxLipSyncPolicy.Decide(Make(voice: false, healthy: false));
        o.Decision.Should().Be(LipSyncDecision.Skip);
        o.Reason.Should().StartWith($"{Ns}|skip:no-voice:");
    }

    [Fact]
    public void Decision_Is_Deterministic()
    {
        var input = Make(shotId: "S2-b9-marina");
        var o1 = RealParallaxLipSyncPolicy.Decide(input);
        var o2 = RealParallaxLipSyncPolicy.Decide(input);
        o1.Should().Be(o2);
    }

    [Fact]
    public void NullInput_Throws_ArgumentNull()
    {
        var act = () => RealParallaxLipSyncPolicy.Decide(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
