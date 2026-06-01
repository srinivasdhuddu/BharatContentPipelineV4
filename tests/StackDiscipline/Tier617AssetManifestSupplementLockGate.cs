// Bharat Cinema OS · Tier 6.17 — AssetManifest supplement lock gate.
// Env: RUN_TIER6_17_ASSET_MANIFEST_SUPPLEMENT_LOCK=1
// Ns:  cinema.pae.manifest.supplement
// Closes TASK_ASSETMANIFEST_PROVENANCE_LICENSING (additive, Law-15).

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1.Supplement;
using Xunit;

namespace StackDiscipline.Tier617AssetManifestSupplementLockGate;

public sealed class Tier617AssetManifestSupplementLockGate
{
    private const string Ns = "cinema.pae.manifest.supplement";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_17_ASSET_MANIFEST_SUPPLEMENT_LOCK") == "1";

    private const string ReqHash = "abc123def456abc123def456abc123def456abc123def456abc123def456abcd";
    private const string PngSha  = "ff00ff00ff00ff00ff00ff00ff00ff00ff00ff00ff00ff00ff00ff00ff00ff00";

    private static AssetStageProvenance SampleStage() =>
        new(
            ImageSeed:      "P06_image2_2026-05-30T03:00:00Z",
            ShapeSeed:      "P02_hunyuan_2026-05-30T03:05:00Z",
            PaintSeed:      "P03_hf_paint_2026-05-30T03:10:00Z",
            RigSeed:        "P04_unirig_2026-05-30T03:15:00Z",
            PipelineGitSha: "deadbeefcafebabe1234567890abcdef12345678");

    private static List<LicensingStage> CanonicalChain() => new()
    {
        new("image",    "sdxl-turbo",          "CreativeML-OpenRAIL-M", CommercialGrantRank.Conditional,             "restricted-uses clause"),
        new("paint",    "Hunyuan-Paint",       "Apache-2.0",            CommercialGrantRank.Allowed,                 ""),
        new("retarget", "Mixamo",              "Adobe-royalty-free",    CommercialGrantRank.AllowedWithRestrictions, ""),
        new("rig",      "UniRig",              "Apache-2.0",            CommercialGrantRank.Allowed,                 ""),
        new("shape",    "Hunyuan3D-Shape-2.1", "Apache-2.0",            CommercialGrantRank.Allowed,                 ""),
    };

    // sorted-asc by Stage string (ordinal): image < paint < retarget < rig < shape
    private static List<LicensingStage> SortedChain()
    {
        var c = CanonicalChain();
        c.Sort((a, b) => string.CompareOrdinal(a.Stage, b.Stage));
        return c;
    }

    private static ReferenceRender SampleRender() =>
        new(Resolution: ReferenceRender.Res1080p,
            Engine:     ReferenceRenderEngine.EeveeNext,
            SiblingPngSha256Hex: PngSha);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => AssetManifestSupplementSigner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Tags_Pinned()
    {
        AssetManifestSupplement.SchemaTag.Should().Be("cinema.pae.manifest.supplement.v1");
        AssetStageProvenance.SchemaTag.Should().Be("cinema.pae.stage.provenance.v1");
        LicensingStage.SchemaTag.Should().Be("cinema.pae.licensing.stage.v1");
        ReferenceRender.SchemaTag.Should().Be("cinema.pae.reference.render.v1");
    }
    [Fact] public void Grant_Ranks_Strictly_Ascending_Five()
    {
        ((int)CommercialGrantRank.Allowed).Should().Be(1);
        ((int)CommercialGrantRank.AllowedWithRestrictions).Should().Be(2);
        ((int)CommercialGrantRank.Conditional).Should().Be(3);
        ((int)CommercialGrantRank.NonCommercial).Should().Be(4);
        ((int)CommercialGrantRank.Disallowed).Should().Be(5);
        Enum.GetValues<CommercialGrantRank>().Length.Should().Be(5);
    }
    [Fact] public void Reference_Render_Resolutions_Pinned()
    {
        ReferenceRender.Res1080p.Should().Be("1080p");
        ReferenceRender.Res4K.Should().Be("4K");
    }

    // ── pure-static reducer ─────────────────────────────────────────
    [Fact] public void Reducer_Returns_Worst_Grant_All_Allowed()
    {
        var chain = new List<LicensingStage>
        {
            new("a", "m", "Apache-2.0", CommercialGrantRank.Allowed, ""),
            new("b", "m", "Apache-2.0", CommercialGrantRank.Allowed, ""),
        };
        LicensingChainReducer.ComputeMinGrant(chain).Should().Be(CommercialGrantRank.Allowed);
    }
    [Fact] public void Reducer_Single_NonCommercial_Reduces_Whole_Chain()
    {
        var chain = new List<LicensingStage>
        {
            new("a", "m", "Apache-2.0", CommercialGrantRank.Allowed, ""),
            new("b", "m", "CC-BY-NC",   CommercialGrantRank.NonCommercial, ""),
            new("c", "m", "Apache-2.0", CommercialGrantRank.Allowed, ""),
        };
        LicensingChainReducer.ComputeMinGrant(chain).Should().Be(CommercialGrantRank.NonCommercial);
    }
    [Fact] public void Reducer_Empty_Chain_Refused()
    {
        Action act = () => LicensingChainReducer.ComputeMinGrant(new List<LicensingStage>());
        act.Should().Throw<InvalidOperationException>().WithMessage("*chain-empty*");
    }

    // ── env-gated facts ─────────────────────────────────────────────
    [Fact] public void Mint_Round_Trip_Verifies()
    {
        if (!Active) return;
        var s = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), SampleRender(), D, E, N);
        AssetManifestSupplementSigner.Verify(s, E, N).Should().BeTrue();
        s.Schema.Should().Be("cinema.pae.manifest.supplement.v1");
        s.RequestHashBlake2b.Should().Be(ReqHash);
        s.LicensingChain.Length.Should().Be(5);
        s.LicensingChainMinGrant.Should().Be(CommercialGrantRank.Conditional); // sdxl-turbo Conditional wins
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var a = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), SampleRender(), D, E, N);
        var b = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), SampleRender(), D, E, N);
        a.SupplementHashBlake2b.Should().Be(b.SupplementHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Stage_Provenance_Sealed_Into_Hash()
    {
        if (!Active) return;
        var s = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), SampleRender(), D, E, N);
        var forgedStage = s.StageProvenance with { ImageSeed = "ATTACKER_SEED" };
        var forged = s with { StageProvenance = forgedStage };
        AssetManifestSupplementSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Licensing_Chain_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var s = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), SampleRender(), D, E, N);
        var muted = s.LicensingChain.SetItem(0, s.LicensingChain[0] with { License = "MIT" });
        var forged = s with { LicensingChain = muted };
        AssetManifestSupplementSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Forged_MinGrant_Breaks_Verify()
    {
        if (!Active) return;
        // attacker reports a more-permissive min grant than the chain actually permits
        var s = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), SampleRender(), D, E, N);
        var forged = s with { LicensingChainMinGrant = CommercialGrantRank.Allowed };
        AssetManifestSupplementSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Reference_Render_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var s = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), SampleRender(), D, E, N);
        var forged = s with { ReferenceRender = s.ReferenceRender with { Resolution = ReferenceRender.Res4K } };
        AssetManifestSupplementSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Backward_Compat_Sibling_PNG_Not_In_Asset_Identity()
    {
        if (!Active) return;
        // The sibling PNG SHA is recorded in the supplement, but a render-quality
        // upgrade that swaps the PNG produces a DIFFERENT supplement hash without
        // touching any existing AssetManifest. This is the sibling-isolation gate.
        var s1080 = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(),
            new ReferenceRender(ReferenceRender.Res1080p, ReferenceRenderEngine.EeveeNext,
                "1111111111111111111111111111111111111111111111111111111111111111"), D, E, N);
        var s4k   = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(),
            new ReferenceRender(ReferenceRender.Res4K,     ReferenceRenderEngine.Cycles,
                "2222222222222222222222222222222222222222222222222222222222222222"), D, E, N);
        s1080.RequestHashBlake2b.Should().Be(s4k.RequestHashBlake2b);
        s1080.SupplementHashBlake2b.Should().NotBe(s4k.SupplementHashBlake2b);
    }

    [Fact] public void Stage_Provenance_Replay_Per_Stage_Detection()
    {
        if (!Active) return;
        // Flip ONLY the image_seed; supplement hash changes; verify rejects.
        // Other stages identical — the byte-tampering is bound to that one stage.
        var s = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), SampleRender(), D, E, N);
        var altered = SampleStage() with { ImageSeed = "P06_image2_REWRITTEN" };
        var sPrime = AssetManifestSupplementSigner.Mint(ReqHash, altered, SortedChain(), SampleRender(), D, E, N);
        sPrime.StageProvenance.ShapeSeed.Should().Be(s.StageProvenance.ShapeSeed);
        sPrime.StageProvenance.PaintSeed.Should().Be(s.StageProvenance.PaintSeed);
        sPrime.StageProvenance.RigSeed.Should().Be(s.StageProvenance.RigSeed);
        sPrime.SupplementHashBlake2b.Should().NotBe(s.SupplementHashBlake2b);
    }

    [Fact] public void Request_Hash_Empty_Refused()
    {
        if (!Active) return;
        Action act = () => AssetManifestSupplementSigner.Mint("", SampleStage(), SortedChain(), SampleRender(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*request-hash-empty*");
    }
    [Fact] public void Stage_Provenance_Blank_Field_Refused()
    {
        if (!Active) return;
        var bad = SampleStage() with { PipelineGitSha = " " };
        Action act = () => AssetManifestSupplementSigner.Mint(ReqHash, bad, SortedChain(), SampleRender(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*pipeline-git-sha-blank*");
    }
    [Fact] public void Chain_Not_Strict_Ascending_Refused()
    {
        if (!Active) return;
        var chain = new List<LicensingStage>
        {
            new("shape", "m", "Apache-2.0", CommercialGrantRank.Allowed, ""),
            new("image", "m", "Apache-2.0", CommercialGrantRank.Allowed, ""),
        };
        Action act = () => AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), chain, SampleRender(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*chain-not-strict-asc*");
    }
    [Fact] public void Chain_Duplicate_Stage_Refused()
    {
        if (!Active) return;
        var chain = new List<LicensingStage>
        {
            new("image", "m", "Apache-2.0", CommercialGrantRank.Allowed, ""),
            new("image", "n", "Apache-2.0", CommercialGrantRank.Allowed, ""),
        };
        Action act = () => AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), chain, SampleRender(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*chain-not-strict-asc*");
    }
    [Fact] public void Reference_Render_Bad_Resolution_Refused()
    {
        if (!Active) return;
        var bad = new ReferenceRender("8K", ReferenceRenderEngine.EeveeNext, PngSha);
        Action act = () => AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*resolution-unsupported*");
    }
    [Fact] public void Reference_Render_Bad_PNG_Sha_Length_Refused()
    {
        if (!Active) return;
        var bad = new ReferenceRender(ReferenceRender.Res1080p, ReferenceRenderEngine.EeveeNext, "deadbeef");
        Action act = () => AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), SortedChain(), bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*sibling-png-sha-len*");
    }

    [Fact] public void NonCommercial_Chain_Yields_NonCommercial_MinGrant()
    {
        if (!Active) return;
        var chain = SortedChain();
        chain.Add(new LicensingStage("ztag-nc", "experimental-model", "CC-BY-NC",
                  CommercialGrantRank.NonCommercial, "research-only"));
        var s = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), chain, SampleRender(), D, E, N);
        s.LicensingChainMinGrant.Should().Be(CommercialGrantRank.NonCommercial);
    }

    [Fact] public void Disallowed_Beats_Everything()
    {
        if (!Active) return;
        var chain = SortedChain();
        chain.Add(new LicensingStage("zzz-prop", "proprietary-model", "Proprietary",
                  CommercialGrantRank.Disallowed, "owner-only"));
        var s = AssetManifestSupplementSigner.Mint(ReqHash, SampleStage(), chain, SampleRender(), D, E, N);
        s.LicensingChainMinGrant.Should().Be(CommercialGrantRank.Disallowed);
    }
}
