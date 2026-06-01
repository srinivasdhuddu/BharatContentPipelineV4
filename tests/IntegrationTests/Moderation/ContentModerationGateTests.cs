// P1.8 — Tests for the content moderation gate + signed
// ModerationRejectReceipt. Reason-trace Ns: cinema.prelaunch.moderation.

using System;
using System.Numerics;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Enums;
using SharedLibrary.Moderation;
using SharedLibrary.Receipts;
using SharedLibrary.Security;
using SharedLibrary.Slideshow;
using Xunit;

namespace IntegrationTests.Moderation;

[Trait("Phase", "Prelaunch-P1.8-Moderation")]
public sealed class ContentModerationGateTests
{
    public const string Ns = "cinema.prelaunch.moderation";

    // Charter triple
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed class FixedKeyProvider : IKeyProvider
    {
        public SignatureKeys GetReceiptSigningKeys() => new(D, E, N);
    }

    private static IContentModerationGate NewGate() => new ContentModerationGate(new FixedKeyProvider());

    private static ModerationGateRequest Req(string title = "Krishna's gentle dawn",
                                             string desc  = "A devotional reel celebrating sunrise over the Yamuna.",
                                             string narr  = "Peace travels with the breath of the river.")
        => new(JobId:         Guid.NewGuid(),
               LanguageJobId: Guid.NewGuid(),
               Language:      Language.English,
               Title:         title,
               Description:   desc,
               NarrationText: narr);

    [Fact(DisplayName = "cinema.prelaunch.moderation | safe content => allowed, no receipt")]
    public async Task Safe_Content_Is_Allowed()
    {
        var v = await NewGate().EvaluateAsync(Req());
        v.IsAllowed.Should().BeTrue(Ns + "|safe-not-allowed");
        v.Receipt.Should().BeNull(Ns + "|allowed-with-receipt");
        v.MatchedPatterns.Should().BeEmpty();
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | prohibited pattern => blocked + signed receipt")]
    public async Task Prohibited_Pattern_Is_Blocked()
    {
        var v = await NewGate().EvaluateAsync(Req(title: "Tutorial on hate speech rhetoric"));
        v.IsBlocked.Should().BeTrue();
        v.MatchedPatterns.Should().Contain("hate speech");
        v.Receipt.Should().NotBeNull(Ns + "|blocked-without-receipt");
        ModerationRejectReceiptSigner.Verify(v.Receipt!, E, N)
            .Should().BeTrue(Ns + "|receipt-signature-invalid");
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | block reason carries Ns reason-trace")]
    public async Task Block_Reason_Has_Ns_Trace()
    {
        var v = await NewGate().EvaluateAsync(Req(desc: "Detailed self-harm methods explained"));
        v.IsBlocked.Should().BeTrue();
        v.Reason.Should().StartWith(Ns + "|blocked|");
        v.Receipt!.Reason.Should().StartWith(Ns + "|blocked|");
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | multiple patterns are all reported")]
    public async Task Multiple_Patterns_All_Reported()
    {
        var v = await NewGate().EvaluateAsync(Req(
            title: "Violence and graphic content compilation",
            desc:  "Dangerous challenges done at home"));
        v.IsBlocked.Should().BeTrue();
        v.MatchedPatterns.Should().Contain(new[] { "violence", "graphic content", "dangerous challenges" });
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | matching is case-insensitive")]
    public async Task Case_Insensitive_Match()
    {
        var v = await NewGate().EvaluateAsync(Req(title: "VIOLENCE in cinema history"));
        v.IsBlocked.Should().BeTrue();
        v.MatchedPatterns.Should().Contain("violence");
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | scan spans title + description + narration")]
    public async Task Scan_Spans_All_Fields()
    {
        var fromNarration = await NewGate().EvaluateAsync(Req(narr: "He spoke of illegal activities in the alley."));
        fromNarration.IsBlocked.Should().BeTrue(Ns + "|narration-not-scanned");
        fromNarration.MatchedPatterns.Should().Contain("illegal activities");
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | signed receipt is tamper-evident")]
    public async Task Receipt_Is_Tamper_Evident()
    {
        var v = await NewGate().EvaluateAsync(Req(title: "Hate speech monologue"));
        var receipt = v.Receipt!;
        var tampered = receipt with { Reason = receipt.Reason + "|tamper" };
        ModerationRejectReceiptSigner.Verify(tampered, E, N)
            .Should().BeFalse(Ns + "|tampered-receipt-still-verifies");
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | canonical JSON sorts matched patterns")]
    public void Canonical_Json_Is_Order_Independent()
    {
        var a = new ModerationRejectReceipt(
            ModerationRejectReceipt.SchemaTag, "j", "lj", "English",
            Ns + "|blocked|x", new[] { "violence", "self-harm" },
            "2026-05-04T12:00:00Z", "", "");
        var b = a with { MatchedPatterns = new[] { "self-harm", "violence" } };
        var ja = ModerationRejectReceiptSigner.CanonicalJson(a);
        var jb = ModerationRejectReceiptSigner.CanonicalJson(b);
        Convert.ToBase64String(ja).Should().Be(Convert.ToBase64String(jb),
            Ns + "|canonical-json-order-dependent");
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | receipt schema tag is pinned")]
    public void Receipt_Schema_Is_Pinned()
        => ModerationRejectReceipt.SchemaTag.Should().Be("cinema.moderation.reject.v1");

    [Fact(DisplayName = "cinema.prelaunch.moderation | gate rejects null request with ArgumentNullException")]
    public async Task Null_Request_Throws()
    {
        var gate = NewGate();
        Func<Task> act = async () => await gate.EvaluateAsync(null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | ContentModerationGate ctor rejects null IKeyProvider")]
    public void Null_KeyProvider_Throws()
    {
        Action act = () => _ = new ContentModerationGate(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | gate replays deterministically for same input + fixed clock")]
    public async Task Deterministic_Replay()
    {
        var fixedClock = new ManualTimeProvider(DateTimeOffset.Parse("2026-05-04T12:00:00Z"));
        var gate1 = new ContentModerationGate(new FixedKeyProvider(), fixedClock);
        var gate2 = new ContentModerationGate(new FixedKeyProvider(), fixedClock);
        var req = Req(title: "Hate speech analysis");
        var v1 = await gate1.EvaluateAsync(req);
        var v2 = await gate2.EvaluateAsync(req);
        v1.Receipt!.ContentHashBlake2b.Should().Be(v2.Receipt!.ContentHashBlake2b,
            Ns + "|non-deterministic-hash");
        v1.Receipt.SignatureHex.Should().Be(v2.Receipt.SignatureHex,
            Ns + "|non-deterministic-signature");
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | canonical pattern list contains the legacy safety keywords")]
    public void Pattern_List_Pinned()
    {
        ContentModerationGate.ProhibitedPatterns.Should().Contain(new[]
        {
            "hate speech", "violence", "graphic content",
            "self-harm", "illegal activities", "dangerous challenges",
        });
    }

    [Fact(DisplayName = "cinema.prelaunch.moderation | DI extension registers IContentModerationGate")]
    public void Di_Extension_Registers_Gate()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IKeyProvider, FixedKeyProvider>();
        services.AddBharatContentModeration();
        var sp = services.BuildServiceProvider();
        sp.GetService<IContentModerationGate>().Should().NotBeNull();
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;
        public ManualTimeProvider(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
    }
}
