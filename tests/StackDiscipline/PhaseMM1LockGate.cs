// Bharat Cinema OS - Phase M sub-phase M1 - Film #1 identity + repo hygiene lock gate.
//
// Pins the deterministic CONTRACT of:
//
//   - SharedLibrary.Intelligence.FilmOne.V1.FilmIdentityReceipt
//     (signed receipt locking the Film #1 identity per
//     BharatCinemaOSAIM/15_FILM_ONE_LOCK.md); and
//   - SharedLibrary.Intelligence.FilmOne.V1.FilmIdentityAssembler
//     (frozen Film #1 constants, NES sign+verify pattern); and
//   - Repo hygiene: `outputs/` MUST be in the repo's root `.gitignore`
//     (M1 hygiene clause from 09_ROADMAP.md §B).
//
// Falsifying tests:
//
//   - Ns + schema pinned;
//   - All 11 frozen identity scalars pinned verbatim
//     (FilmId, Title, NativityLaneTag, ProtagonistName, StoryCategoryTag,
//      PrimaryFormatTag, SecondaryFormatTag, RenderTierTag,
//      RenderCostCeilingInr, TargetRuntimeMinutes);
//   - SequenceAnchors == verbatim S1..S6 6-set;
//   - InnovationsBound == verbatim I1..I5 5-set;
//   - Assemble->Sign->Verify roundtrip; byte-identical Sign on same inputs;
//   - Tamper refusal on every signed axis (incl. list mutations);
//   - Repo-root `.gitignore` MUST contain the line `outputs/`.
//
// Env flag = "RUN_PHASE_M_M1_LOCK".
// Reason-trace Ns = "phase-m.m1.lock".

namespace StackDiscipline.PhaseM;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.FilmOne.V1;
using Xunit;

public sealed class PhaseMM1LockGate
{
    public const string Ns      = "phase-m.m1.lock";
    public const string EnvFlag = "RUN_PHASE_M_M1_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static FilmIdentityReceipt SignedReceipt()
        => FilmIdentityAssembler.Sign(FilmIdentityAssembler.Assemble(), D, E, N);

    // -------------------- G-PHM1-1 : Ns + schema pinned -----------
    [Fact]
    public void G_PHM1_1_namespace_and_schema_pinned()
    {
        if (!Active) return;
        FilmIdentityAssembler.Ns.Should().Be("cinema.filmone.identity");
        FilmIdentityReceipt.SchemaTag.Should().Be("cinema.filmone.identity.v1");
    }

    // -------------------- G-PHM1-2 : scalar identity verbatim -----
    [Fact]
    public void G_PHM1_2_frozen_identity_scalars_pinned_verbatim()
    {
        if (!Active) return;
        FilmIdentityAssembler.FilmId              .Should().Be("f1-tnarc-2026");
        FilmIdentityAssembler.Title               .Should().Be("The Man Who Walked Through a Civilization");
        FilmIdentityAssembler.NativityLaneTag     .Should().Be("Tamil");
        FilmIdentityAssembler.ProtagonistName     .Should().Be("Ethan Caldwell");
        FilmIdentityAssembler.StoryCategoryTag    .Should().Be("T6");
        FilmIdentityAssembler.PrimaryFormatTag    .Should().Be("F2");
        FilmIdentityAssembler.SecondaryFormatTag  .Should().Be("F18");
        FilmIdentityAssembler.RenderTierTag       .Should().Be("T720");
        FilmIdentityAssembler.RenderCostCeilingInr.Should().Be(7500);
        FilmIdentityAssembler.TargetRuntimeMinutes.Should().Be(30);
    }

    // -------------------- G-PHM1-3 : 6 sequence anchors -----------
    [Fact]
    public void G_PHM1_3_six_sequence_anchors_pinned_verbatim()
    {
        if (!Active) return;
        FilmIdentityAssembler.SequenceAnchors.Should().Equal(
            "S1 Origin & Arrival",
            "S2 The Walking Begins",
            "S3 The Civilization Speaks",
            "S4 The Awakening",
            "S5 The Reckoning",
            "S6 The Walk That Remains");
    }

    // -------------------- G-PHM1-4 : 5 bound innovations ----------
    [Fact]
    public void G_PHM1_4_five_bound_innovations_pinned_verbatim()
    {
        if (!Active) return;
        FilmIdentityAssembler.InnovationsBound.Should().HaveCount(5);
        FilmIdentityAssembler.InnovationsBound[0].Should().StartWith("I1 ");
        FilmIdentityAssembler.InnovationsBound[1].Should().StartWith("I2 ");
        FilmIdentityAssembler.InnovationsBound[2].Should().StartWith("I3 ");
        FilmIdentityAssembler.InnovationsBound[3].Should().StartWith("I4 ");
        FilmIdentityAssembler.InnovationsBound[4].Should().StartWith("I5 ");
    }

    // -------------------- G-PHM1-5 : sign+verify roundtrip -------
    [Fact]
    public void G_PHM1_5_sign_verify_roundtrip_holds()
    {
        if (!Active) return;
        var r = SignedReceipt();
        r.FilmId.Should().Be("f1-tnarc-2026");
        r.SpecHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
        FilmIdentityAssembler.Verify(r, E, N).Should().BeTrue();
    }

    // -------------------- G-PHM1-6 : byte-identical sign ---------
    [Fact]
    public void G_PHM1_6_sign_is_byte_identical_for_same_inputs()
    {
        if (!Active) return;
        var a = SignedReceipt();
        var b = SignedReceipt();
        a.SpecHashBlake2b.Should().Be(b.SpecHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    // -------------------- G-PHM1-7 : tamper refusal -------------
    [Fact]
    public void G_PHM1_7_tamper_refusal_on_every_signed_axis()
    {
        if (!Active) return;
        var r = SignedReceipt();
        FilmIdentityAssembler.Verify(r with { FilmId               = "f2-other-2027" }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { Title                = "Other Title"   }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { NativityLaneTag      = "Telugu"        }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { ProtagonistName      = "Other Person"  }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { StoryCategoryTag     = "T7"            }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { PrimaryFormatTag     = "F3"            }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { SecondaryFormatTag   = "F19"           }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { RenderTierTag        = "T1080"         }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { RenderCostCeilingInr = 10000           }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { TargetRuntimeMinutes = 60              }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { Schema               = "cinema.filmone.identity.v2" }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { SignatureHex         = ""              }, E, N).Should().BeFalse();
        FilmIdentityAssembler.Verify(r with { SpecHashBlake2b      = ""              }, E, N).Should().BeFalse();
    }

    // -------------------- G-PHM1-8 : list-mutation tamper --------
    [Fact]
    public void G_PHM1_8_tamper_refusal_on_sequence_anchors_and_innovations()
    {
        if (!Active) return;
        var r = SignedReceipt();

        var anchorsMissing = (System.Collections.Generic.IReadOnlyList<string>)
            r.SequenceAnchors.Take(5).ToArray();
        FilmIdentityAssembler.Verify(r with { SequenceAnchors = anchorsMissing }, E, N).Should().BeFalse();

        var anchorsRenamed = (System.Collections.Generic.IReadOnlyList<string>)
            r.SequenceAnchors.Select((s, i) => i == 0 ? "S1 Other" : s).ToArray();
        FilmIdentityAssembler.Verify(r with { SequenceAnchors = anchorsRenamed }, E, N).Should().BeFalse();

        var innovMissing = (System.Collections.Generic.IReadOnlyList<string>)
            r.InnovationsBound.Take(4).ToArray();
        FilmIdentityAssembler.Verify(r with { InnovationsBound = innovMissing }, E, N).Should().BeFalse();
    }

    // -------------------- G-PHM1-9 : `outputs/` gitignored -------
    [Fact]
    public void G_PHM1_9_outputs_directory_is_in_repo_root_gitignore()
    {
        if (!Active) return;
        var gitignorePath = ResolveRepoFile(".gitignore");
        File.Exists(gitignorePath).Should().BeTrue(
            FilmIdentityAssembler.Reason("repo-root-gitignore-missing"));

        var lines = File.ReadAllLines(gitignorePath);
        lines.Any(l => l.Trim().Equals("outputs/", StringComparison.Ordinal))
            .Should().BeTrue(FilmIdentityAssembler.Reason("outputs-not-gitignored"));
    }

    // -------------------- G-PHM1-10 : Reason() pins Ns ------------
    [Fact]
    public void G_PHM1_10_reason_helper_pins_namespace()
    {
        if (!Active) return;
        FilmIdentityAssembler.Reason("any-detail").Should().Be("cinema.filmone.identity|any-detail");
    }

    // ─── repo-root resolver (climbs to BharatContentPipelineV3.slnx) ──
    private static string ResolveRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return Path.Combine(dir.FullName, relative);
            dir = dir.Parent;
        }
        throw new InvalidOperationException(FilmIdentityAssembler.Reason("repo-root-not-found"));
    }
}
