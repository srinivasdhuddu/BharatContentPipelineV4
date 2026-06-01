// Bharat Cinema OS · Tier 4.3 · NarrativeKernel enforcement lock gate.
//
// Env: RUN_NARRATIVE_KERNEL_LOCK=1

using System;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace StackDiscipline.NarrativeKernelLockGate;

public sealed class NarrativeKernelEnforcementLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_NARRATIVE_KERNEL_LOCK") == "1";

    [Fact] public void Schemas_Pinned()
    {
        RenderBeatDirective.SchemaTag.Should().Be("cinema.narrative.kernel.directive.v1");
        NarrationReceipt   .SchemaTag.Should().Be("cinema.narrative.kernel.receipt.v1");
        RenderBeatDirective.ArchetypeCount.Should().Be(13);
    }

    [Fact] public void Namespaces_Pinned()
    {
        RenderBeatDirectiveSigner.Ns.Should().Be("cinema.narrative.kernel.directive");
        NarrationReceiptSigner   .Ns.Should().Be("cinema.narrative.kernel.receipt");
        NarrativeKernelEnforcer  .Ns.Should().Be("cinema.narrative.kernel.enforcer");
    }

    [Fact] public void ArchetypeEnum_Has13_ContiguousFromOne()
    {
        var vals = Enum.GetValues<StoryArchetype>().Select(v => (int)v).OrderBy(x => x).ToArray();
        vals.Length.Should().Be(13);
        vals[0].Should().Be(1);
        vals[^1].Should().Be(13);
        for (int i = 1; i < vals.Length; i++) vals[i].Should().Be(vals[i - 1] + 1);
    }

    // ----- env-gated facts -----

    [Fact] public void MintVerify_RoundTrip()
    {
        if (!Active) return;
        var d = RenderBeatDirectiveSigner.Mint(
            beatIndex: 17,
            archetype: StoryArchetype.Quest,
            requiredRasas:     new[] { EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
            prohibitedRasas:   new[] { EmotionFieldId.Hasya },
            constraintTokens:  new[] { "no-modern-slang", "kannada-formal" },
            d: D, eExp: E, n: N);
        RenderBeatDirectiveSigner.Verify(d, E, N).Should().BeTrue();
        d.ArchetypeOrdinal.Should().Be(1);
    }

    [Fact] public void Directive_ContentId_ChangesWithArchetype()
    {
        if (!Active) return;
        var a = RenderBeatDirectiveSigner.Mint(7, StoryArchetype.Quest,    Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(), new[]{"t"}, D, E, N);
        var b = RenderBeatDirectiveSigner.Mint(7, StoryArchetype.Tragedy,  Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(), new[]{"t"}, D, E, N);
        a.ContentIdBlake2b.Should().NotBe(b.ContentIdBlake2b);
    }

    [Fact] public void Required_Prohibited_Overlap_Rejected()
    {
        if (!Active) return;
        Action act = () => RenderBeatDirectiveSigner.Mint(
            1, StoryArchetype.Tragedy,
            new[] { EmotionFieldId.Karuna },
            new[] { EmotionFieldId.Karuna },
            new[] { "x" }, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*required-prohibited-overlap*");
    }

    [Fact] public void Blank_Constraint_Rejected()
    {
        if (!Active) return;
        Action act = () => RenderBeatDirectiveSigner.Mint(
            1, StoryArchetype.Comedy,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "ok", "  " }, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*constraint-blank*");
    }

    [Fact] public void Negative_BeatIndex_Rejected()
    {
        if (!Active) return;
        Action act = () => RenderBeatDirectiveSigner.Mint(
            -1, StoryArchetype.Quest,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*beat-index-negative*");
    }

    [Fact] public void Tampered_Directive_Hash_Rejected()
    {
        if (!Active) return;
        var d = RenderBeatDirectiveSigner.Mint(
            3, StoryArchetype.Reckoning,
            new[] { EmotionFieldId.Rudra }, Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        var bad = d with { DirectiveHashBlake2b = new string('0', d.DirectiveHashBlake2b.Length) };
        RenderBeatDirectiveSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Directive_Determinism()
    {
        if (!Active) return;
        var a = RenderBeatDirectiveSigner.Mint(2, StoryArchetype.Rise,
            new[] { EmotionFieldId.Vira, EmotionFieldId.Adbhuta },
            new[] { EmotionFieldId.Bhaya },
            new[] { "a", "b", "c" }, D, E, N);
        var b = RenderBeatDirectiveSigner.Mint(2, StoryArchetype.Rise,
            new[] { EmotionFieldId.Adbhuta, EmotionFieldId.Vira }, // reordered
            new[] { EmotionFieldId.Bhaya },
            new[] { "c", "a", "b" },                                 // reordered
            D, E, N);
        a.ContentIdBlake2b     .Should().Be(b.ContentIdBlake2b);
        a.DirectiveHashBlake2b .Should().Be(b.DirectiveHashBlake2b);
        a.SignatureHex         .Should().Be(b.SignatureHex);
    }

    [Fact] public void NarrationReceipt_MintVerify_RoundTrip()
    {
        if (!Active) return;
        var dir = RenderBeatDirectiveSigner.Mint(5, StoryArchetype.Sacrifice,
            new[] { EmotionFieldId.Karuna }, Array.Empty<EmotionFieldId>(),
            new[] { "kannada-formal" }, D, E, N);

        var textSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes("Arjuna lowers his Gandiva.")));

        var rec = NarrationReceiptSigner.Mint(dir, textSha, D, E, N);
        NarrationReceiptSigner.Verify(rec, E, N).Should().BeTrue();
        rec.DirectiveContentId.Should().Be(dir.ContentIdBlake2b);
        rec.BeatIndex.Should().Be(dir.BeatIndex);
    }

    [Fact] public void Enforcer_Accepts_Matching_Pair()
    {
        if (!Active) return;
        var dir = RenderBeatDirectiveSigner.Mint(9, StoryArchetype.Discovery,
            new[] { EmotionFieldId.Adbhuta }, new[] { EmotionFieldId.Bibhatsa },
            new[] { "no-violence" }, D, E, N);
        var textSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes("She finds the door.")));
        var rec = NarrationReceiptSigner.Mint(dir, textSha, D, E, N);

        NarrativeKernelEnforcer.EnforceProvenance(dir, rec, E, N).Should().BeTrue();
    }

    [Fact] public void Enforcer_Rejects_Receipt_For_Different_Directive()
    {
        if (!Active) return;
        var dirA = RenderBeatDirectiveSigner.Mint(1, StoryArchetype.Quest,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        var dirB = RenderBeatDirectiveSigner.Mint(1, StoryArchetype.Tragedy,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);

        var textSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes("Some line.")));
        var recForA = NarrationReceiptSigner.Mint(dirA, textSha, D, E, N);

        // Receipt that points to A but enforcer is asked about pair (dirB, recForA).
        NarrativeKernelEnforcer.EnforceProvenance(dirB, recForA, E, N).Should().BeFalse();
    }

    [Fact] public void Enforcer_Rejects_Beat_Index_Mismatch()
    {
        if (!Active) return;
        var dir = RenderBeatDirectiveSigner.Mint(10, StoryArchetype.Revenge,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        var textSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes("Line.")));
        var rec = NarrationReceiptSigner.Mint(dir, textSha, D, E, N);

        // Forge beat mismatch on receipt — should break signature; even if it didn't,
        // enforcer's BeatIndex check would catch it.
        var forged = rec with { BeatIndex = 99 };
        NarrativeKernelEnforcer.EnforceProvenance(dir, forged, E, N).Should().BeFalse();
    }

    [Fact] public void Enforcer_Rejects_Tampered_RenderedText_Hash()
    {
        if (!Active) return;
        var dir = RenderBeatDirectiveSigner.Mint(4, StoryArchetype.Reunion,
            Array.Empty<EmotionFieldId>(), Array.Empty<EmotionFieldId>(),
            new[] { "x" }, D, E, N);
        var textSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes("Original line.")));
        var rec = NarrationReceiptSigner.Mint(dir, textSha, D, E, N);

        var forged = rec with { RenderedTextSha256 = new string('a', 64) };
        NarrationReceiptSigner.Verify(forged, E, N).Should().BeFalse();
        NarrativeKernelEnforcer.EnforceProvenance(dir, forged, E, N).Should().BeFalse();
    }

    [Fact] public void Receipt_Null_Or_EmptyDirectiveCid_Rejected_AtMint()
    {
        if (!Active) return;
        var bogusDirective = new RenderBeatDirective(
            Schema: RenderBeatDirective.SchemaTag,
            BeatIndex: 0,
            Archetype: StoryArchetype.Quest,
            ArchetypeOrdinal: 1,
            RequiredRasas:    Array.Empty<EmotionFieldId>(),
            ProhibitedRasas:  Array.Empty<EmotionFieldId>(),
            ConstraintTokens: new[] { "x" },
            ContentIdBlake2b: "",
            DirectiveHashBlake2b: "",
            SignatureHex: "");

        Action act = () => NarrationReceiptSigner.Mint(bogusDirective, "abc", D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*directive-cid-empty*");
    }
}
