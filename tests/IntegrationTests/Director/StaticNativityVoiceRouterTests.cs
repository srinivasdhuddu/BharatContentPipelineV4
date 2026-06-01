// BCOS-D3 — Determinism + refusal facts for StaticNativityVoiceRouter.
//
// Locks (no service, no infra):
//   1. Same request + same catalog → byte-identical VoicePick.
//   2. Empty catalog → refusal under namespace VL.cog.dir.voice.router.
//   3. Exact role+lang match wins over lane-fallback.
//   4. Lane fallback walks most-specific lane first; first matching entry wins.
//   5. Catalog ORDER is the tiebreaker among equally-eligible entries.
//   6. Different SpeakerRole → different VoicePick.
//   7. No silent substitution: when no entry is eligible, Reason starts with
//      VL.cog.dir.voice.router and carries the role / lang / lanes.
//   8. PreferredLanguageTag = "" or "any" enables role-only fallback.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class StaticNativityVoiceRouterTests
{
    private static readonly INativityVoiceRouter Router = new StaticNativityVoiceRouter();

    private static VoiceCatalogEntry Entry(
        string provider,
        string voice,
        string lang,
        SpeakerRole role,
        string label = "label") =>
        new(provider, voice, lang, role, label);

    private static VoicePickRequest Req(
        SpeakerRole role,
        string preferredLang,
        params string[] lanes) =>
        new(
            ShotIndex: 0,
            BeatId: "b1",
            Role: role,
            PreferredLanguageTag: preferredLang,
            CulturalLanes: new CulturalLaneStack(lanes));

    [Fact]
    public void Resolve_IsDeterministic_AcrossRepeatedCalls()
    {
        var catalog = new[] {
            Entry("sarvam", "te-poet-classical", "te-IN", SpeakerRole.NarratorInner, "Telugu Poet"),
        };
        var req = Req(SpeakerRole.NarratorInner, "te-IN", "te-IN-classical", "ta-IN");

        var r1 = Router.Resolve(req, catalog);
        var r2 = Router.Resolve(req, catalog);

        r1.Ok.Should().BeTrue();
        r2.Should().BeEquivalentTo(r1);
        r1.Pick!.Reason.Should().StartWith("VL.cog.dir.voice.router:");
    }

    [Fact]
    public void Resolve_EmptyCatalog_RefusesUnderNamespace()
    {
        var r = Router.Resolve(
            Req(SpeakerRole.NarratorInner, "te-IN", "te-IN"),
            Array.Empty<VoiceCatalogEntry>());
        r.Ok.Should().BeFalse();
        r.Pick.Should().BeNull();
        r.Reason.Should().StartWith("VL.cog.dir.voice.router:");
        r.Reason.Should().Contain("empty-catalog");
    }

    [Fact]
    public void Resolve_ExactMatchWinsOverLaneFallback()
    {
        var catalog = new[] {
            Entry("a", "lane-fallback-voice", "te",    SpeakerRole.NarratorInner),
            Entry("b", "exact-voice",         "te-IN", SpeakerRole.NarratorInner),
        };
        var r = Router.Resolve(
            Req(SpeakerRole.NarratorInner, "te-IN", "te-IN-classical"),
            catalog);
        r.Ok.Should().BeTrue();
        r.Pick!.VoiceId.Should().Be("exact-voice");
        r.Pick.Reason.Should().Contain("exact role+lang");
    }

    [Fact]
    public void Resolve_LaneFallback_PrefersMostSpecificLaneFirst()
    {
        var catalog = new[] {
            Entry("a", "ta-voice", "ta",    SpeakerRole.NarratorInner),
            Entry("b", "te-voice", "te-IN", SpeakerRole.NarratorInner),
        };
        // No entry exact-matches "te-Telu" but lane "te-IN-classical" is more
        // specific than "ta-IN" so it should pick the te-voice first.
        var r = Router.Resolve(
            Req(SpeakerRole.NarratorInner, "te-Telu", "te-IN-classical", "ta-IN"),
            catalog);
        r.Ok.Should().BeTrue();
        r.Pick!.VoiceId.Should().Be("te-voice");
        r.Pick.Reason.Should().Contain("lane-fallback");
        r.Pick.Reason.Should().Contain("te-IN-classical");
    }

    [Fact]
    public void Resolve_CatalogOrderIsTiebreakerAmongEligibles()
    {
        var catalog = new[] {
            Entry("a", "voice-A", "te-IN", SpeakerRole.NarratorInner, "A"),
            Entry("b", "voice-B", "te-IN", SpeakerRole.NarratorInner, "B"),
        };
        var r = Router.Resolve(Req(SpeakerRole.NarratorInner, "te-IN"), catalog);
        r.Pick!.VoiceId.Should().Be("voice-A");
    }

    [Fact]
    public void Resolve_DifferentRole_PicksDifferentEntry()
    {
        var catalog = new[] {
            Entry("a", "narrator-voice", "te-IN", SpeakerRole.NarratorInner),
            Entry("b", "lead-voice",     "te-IN", SpeakerRole.OnScreenLead),
        };
        var rN = Router.Resolve(Req(SpeakerRole.NarratorInner, "te-IN"), catalog);
        var rL = Router.Resolve(Req(SpeakerRole.OnScreenLead,   "te-IN"), catalog);
        rN.Pick!.VoiceId.Should().Be("narrator-voice");
        rL.Pick!.VoiceId.Should().Be("lead-voice");
    }

    [Fact]
    public void Resolve_NoEligibleEntry_RefusesWithRoleAndLangAndLanesInReason()
    {
        var catalog = new[] {
            Entry("a", "en-voice", "en-US", SpeakerRole.OnScreenLead),
        };
        var req = Req(SpeakerRole.NarratorInner, "te-IN", "te-IN-classical");
        var r = Router.Resolve(req, catalog);

        r.Ok.Should().BeFalse();
        r.Reason.Should().StartWith("VL.cog.dir.voice.router:no-match-for-role=");
        r.Reason.Should().Contain("lang=te-IN");
        r.Reason.Should().Contain("lanes=te-IN-classical");
    }

    [Fact]
    public void Resolve_RoleOnlyFallback_OnEmptyOrAnyPreferredLanguage()
    {
        var catalog = new[] {
            Entry("a", "any-narrator", "ja-JP", SpeakerRole.NarratorInner),
        };
        var rEmpty = Router.Resolve(Req(SpeakerRole.NarratorInner, ""),    catalog);
        var rAny   = Router.Resolve(Req(SpeakerRole.NarratorInner, "any"), catalog);

        rEmpty.Ok.Should().BeTrue();
        rEmpty.Pick!.Reason.Should().Contain("role-only");
        rAny.Ok.Should().BeTrue();
        rAny.Pick!.Reason.Should().Contain("role-only");
    }
}
