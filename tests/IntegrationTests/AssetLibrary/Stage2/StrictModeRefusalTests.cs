// ALS2-7 — Asset Library Stage-2 · Strict-mode primitive · synthetic gate.
//
// Three facts prove the AssetLibraryStrictMode primitive end-to-end:
//   (a) Disabled (env unset / "0") → RefuseIfStrictExplicit is a silent no-op.
//   (b) Enabled (env "1") → RefuseIfStrictExplicit throws
//       AssetLibraryStrictModeRefusal carrying the reason-trace + path + caller.
//   (c) EvaluateForTesting parses the env grammar honestly: 1 / true / yes
//       (case-insensitive) → true; everything else → false.
//
// Honest call-out: this is a SYNTHETIC gate.  It proves the primitive is
// correct.  It does NOT prove that the production T07/T08/T09 reels refuse
// hand-staged paths under strict mode — that proof is owed by Tier-C
// C5..C7 (TIER_C_REAL_LOCK_PLAN.md) sealing real Krishna–Arjuna mp4s,
// then a follow-up phase wiring AssetLibraryStrictMode.RefuseIfStrict(...)
// into the dispatcher call-sites.  See ALS2-7 phase block in
// docs/ASSET_LIBRARY_STAGE2_LOCK_PLAN.md.

using AssetIntelligenceService.Services.Resolution;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.AssetLibrary.Stage2;

public sealed class StrictModeRefusalTests
{
    [Fact]
    public void Disabled_RefuseIfStrictExplicit_Is_A_Silent_NoOp()
    {
        // Pre-Stage-2 behaviour preserved: callers that have not opted into
        // strict mode can pass any hand-staged path and the primitive must
        // not throw.  This is the "compat" branch.
        var act = () => AssetLibraryStrictMode.RefuseIfStrictExplicit(
            strict: false,
            handStagedPath: "/tmp/hand-staged/krishna.blend",
            callerReason: "synthetic-test:disabled-branch");

        act.Should().NotThrow();
    }

    [Fact]
    public void Enabled_RefuseIfStrictExplicit_Throws_With_Reason_Trace()
    {
        // Strict mode on: the primitive MUST throw and the exception MUST
        // carry the reason-trace namespace, the offending path, and the
        // caller-supplied diagnostic verbatim — manifests will grep this.
        const string path = "/tmp/hand-staged/arjuna.blend";
        const string caller = "synthetic-test:enabled-branch";

        var act = () => AssetLibraryStrictMode.RefuseIfStrictExplicit(
            strict: true,
            handStagedPath: path,
            callerReason: caller);

        act.Should()
            .Throw<AssetLibraryStrictModeRefusal>()
            .Where(e => e.HandStagedPath == path
                     && e.CallerReason   == caller
                     && e.Message.Contains(AssetLibraryStrictMode.Ns)
                     && e.Message.Contains(path)
                     && e.Message.Contains(caller),
                "the refusal must echo the strict-mode Ns, the path, and the caller " +
                "diagnostic so the render manifest can prove WHY it refused.");
    }

    [Theory]
    [InlineData("1",     true)]
    [InlineData("true",  true)]
    [InlineData("True",  true)]
    [InlineData("YES",   true)]
    [InlineData("yes",   true)]
    [InlineData("0",     false)]
    [InlineData("false", false)]
    [InlineData("",      false)]
    [InlineData(" ",     false)]
    [InlineData(null,    false)]
    [InlineData("on",    false)] // honest: only 1/true/yes parse to true
    public void EvaluateForTesting_Parses_Env_Grammar_Honestly(string? raw, bool expected)
    {
        AssetLibraryStrictMode.EvaluateForTesting(raw).Should().Be(expected);
    }
}
