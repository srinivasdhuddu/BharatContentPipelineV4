// P1.11 — Tests for TtsProviderCoverage + TtsCoverageReceipt + lint that
// the two-provider canon stays wired in VoiceService/Program.cs +
// docker-compose.yml + runbook. Reason-trace Ns: cinema.prelaunch.tts.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Receipts;
using SharedLibrary.Voice;
using Xunit;

namespace IntegrationTests.Tts;

[Trait("Phase", "Prelaunch-P1.11-Tts")]
public sealed class TtsProviderCoverageTests
{
    public const string Ns = "cinema.prelaunch.tts";

    // Charter triple
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Coverage matrix ────────────────────────────

    [Fact(DisplayName = Ns + " | coverage matrix has exactly 11 rows (Language enum count)")]
    public void Coverage_Has_Exactly_11_Rows()
    {
        TtsProviderCoverage.Rows.Length.Should().Be(TtsProviderCoverage.ExpectedCount);
        TtsProviderCoverage.ExpectedCount.Should().Be(11);
        TtsProviderCoverage.Rows.Length.Should().Be(Enum.GetValues<Language>().Length);
    }

    [Fact(DisplayName = Ns + " | every Language enum value has a coverage row")]
    public void Every_Language_Has_A_Row()
    {
        foreach (var lang in Enum.GetValues<Language>())
        {
            var row = TtsProviderCoverage.For(lang);
            row.Should().NotBeNull();
            row.Language.Should().Be(lang);
        }
    }

    [Fact(DisplayName = Ns + " | unknown language lookup throws Ns-prefixed")]
    public void Unknown_Language_Throws()
    {
        Action act = () => TtsProviderCoverage.For((Language)999);
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | Telugu row pins Sarvam speaker 'vidya' + te-IN code")]
    public void Telugu_Row_Pins_Vidya()
    {
        var r = TtsProviderCoverage.For(Language.Telugu);
        r.SarvamSpeakerId.Should().Be("vidya");
        r.SarvamLanguageCode.Should().Be("te-IN");
        r.IndicTtsLanguageCode.Should().Be("tel");
        r.SarvamAvailable.Should().BeTrue();
        r.IndicTtsAvailable.Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | Odia uses Sarvam-specific 'od-IN' code (not ISO 'or-IN')")]
    public void Odia_Uses_Sarvam_Quirk_Code()
    {
        var r = TtsProviderCoverage.For(Language.Odia);
        r.SarvamLanguageCode.Should().Be("od-IN");
        r.Iso639_1.Should().Be("or");
    }

    [Fact(DisplayName = Ns + " | every Sarvam language code matches xx-IN shape")]
    public void Sarvam_Codes_Match_Shape()
    {
        foreach (var r in TtsProviderCoverage.Rows)
        {
            r.SarvamLanguageCode.Should().MatchRegex("^[a-z]{2}-IN$",
                Ns + "|sarvam-code-shape-" + r.Language);
        }
    }

    [Fact(DisplayName = Ns + " | every IndicTts language code is a 3-letter ISO 639-3")]
    public void IndicTts_Codes_Are_3_Letters()
    {
        foreach (var r in TtsProviderCoverage.Rows)
        {
            r.IndicTtsLanguageCode.Length.Should().Be(3,
                Ns + "|indictts-code-len-" + r.Language);
            r.IndicTtsLanguageCode.Should().MatchRegex("^[a-z]{3}$");
        }
    }

    [Fact(DisplayName = Ns + " | IsSarvamComplete returns true today (11/11 wired)")]
    public void IsSarvamComplete_True()
    {
        TtsProviderCoverage.IsSarvamComplete().Should().BeTrue();
        TtsProviderCoverage.ListMissingSarvam().Should().BeEmpty();
        TtsProviderCoverage.ListMissingIndicTts().Should().BeEmpty();
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static TtsCoverageReceipt DraftReceipt()
        => new(
            Schema:             TtsCoverageReceipt.SchemaTag,
            LanguageCount:      TtsProviderCoverage.Rows.Length,
            Languages:          TtsProviderCoverage.Rows.Select(r => new TtsLanguageEntry(
                                    r.Language.ToString(), r.Iso639_1,
                                    r.SarvamSpeakerId, r.SarvamLanguageCode,
                                    r.IndicTtsLanguageCode,
                                    r.SarvamAvailable, r.IndicTtsAvailable)).ToArray(),
            PublishedAtUtcIso:  "2026-05-14T00:00:00Z",
            OperatorId:         "ops-charter",
            ContentHashBlake2b: "",
            SignatureHex:       "");

    [Fact(DisplayName = Ns + " | schema tag is pinned (cinema.tts.coverage.v1)")]
    public void Schema_Is_Pinned()
        => TtsCoverageReceipt.SchemaTag.Should().Be("cinema.tts.coverage.v1");

    [Fact(DisplayName = Ns + " | signer Ns matches the locked plan")]
    public void Signer_Ns_Is_Pinned()
        => TtsCoverageReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = TtsCoverageReceiptSigner.Sign(DraftReceipt(), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        TtsCoverageReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered LanguageCount fails verify")]
    public void Tampered_Count_Fails_Verify()
    {
        var signed   = TtsCoverageReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var tampered = signed with { LanguageCount = 99 };
        TtsCoverageReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | reordered Languages still verifies (Ordinal sort canonical)")]
    public void Reordered_Languages_Verifies()
    {
        var signed     = TtsCoverageReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var reordered  = signed with { Languages = signed.Languages.Reverse().ToArray() };
        var resigned   = TtsCoverageReceiptSigner.Sign(reordered, D, E, N);
        resigned.ContentHashBlake2b.Should().Be(signed.ContentHashBlake2b);
        resigned.SignatureHex      .Should().Be(signed.SignatureHex);
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => TtsCoverageReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails_Verify()
        => TtsCoverageReceiptSigner.Verify(DraftReceipt(), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => TtsCoverageReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Is_Deterministic()
    {
        var a = TtsCoverageReceiptSigner.CanonicalJson(DraftReceipt());
        var b = TtsCoverageReceiptSigner.CanonicalJson(DraftReceipt());
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | VoiceService/Program.cs registers BOTH providers + registry")]
    public void Program_Cs_Wires_Both_Providers()
    {
        var path = Path.Combine(RepoRoot(), "src", "VoiceService", "Program.cs");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);
        text.Should().Contain("IVoiceProvider, SarvamVoiceProvider",
            Ns + "|sarvam-provider-not-registered");
        text.Should().Contain("IVoiceProvider, IndicTtsVoiceProvider",
            Ns + "|indictts-provider-not-registered");
        text.Should().Contain("IVoiceProviderRegistry",
            Ns + "|registry-not-wired");
        text.Should().Contain("SARVAM_API_KEY",
            Ns + "|sarvam-key-not-required");
    }

    [Fact(DisplayName = Ns + " | docker-compose.yml wires indicttsservice + Services__IndicTts")]
    public void DockerCompose_Wires_IndicTts()
    {
        var path = Path.Combine(RepoRoot(), "docker-compose.yml");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);
        text.Should().Contain("indicttsservice",
            Ns + "|sidecar-service-missing");
        text.Should().Contain("Services__IndicTts=http://indicttsservice:8080",
            Ns + "|sidecar-env-not-wired");
    }

    [Fact(DisplayName = Ns + " | SarvamVoiceService keeps Telugu→vidya / te-IN pin")]
    public void SarvamVoiceService_Keeps_Telugu_Pin()
    {
        var path = Path.Combine(RepoRoot(), "src", "VoiceService", "Services", "SarvamVoiceService.cs");
        var text = File.ReadAllText(path);
        text.Should().Contain("Language.Telugu,    \"vidya\"",
            Ns + "|telugu-speaker-pin-broken");
        text.Should().Contain("Language.Telugu,    \"te-IN\"",
            Ns + "|telugu-code-pin-broken");
        text.Should().Contain("Language.Odia,      \"od-IN\"",
            Ns + "|odia-quirk-pin-broken");
    }

    [Fact(DisplayName = Ns + " | VOICE_TTS_RUNBOOK.md exists + documents two-provider canon + honest deferrals")]
    public void Runbook_Exists_And_Documents_Canon()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "VOICE_TTS_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.tts.coverage.v1");
        text.Should().Contain("SarvamVoiceProvider");
        text.Should().Contain("IndicTtsVoiceProvider");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("vidya");
        // All 11 language names present
        foreach (var lang in Enum.GetValues<Language>())
        {
            text.Should().Contain(lang.ToString(),
                Ns + "|runbook-missing-language-" + lang);
        }
    }

    [Fact(DisplayName = Ns + " | runbook honestly defers the 6 out-of-scope lanes")]
    public void Runbook_Defers_Six_Lanes()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "VOICE_TTS_RUNBOOK.md");
        var text = File.ReadAllText(path);
        foreach (var name in new[] { "Assamese", "Sanskrit", "Urdu", "Bhojpuri", "Sinhala", "Nepali" })
        {
            text.Should().Contain(name, Ns + "|deferred-lane-undocumented-" + name);
        }
        text.Should().Contain("NOT in scope");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");
        return dir.FullName;
    }
}
