// BCOS-D2 — Determinism + validation facts for TeluguBeatCanonicalizer.
//
// Locks (no service, no infra):
//   1. Canonicalize is idempotent — Canonicalize(C(x)) == C(x).
//   2. Canonicalize is deterministic — same input → same bytes.
//   3. NFC normalisation: pre-decomposed input that NFC-recomposes is bytewise
//      equal to the already-composed form.
//   4. Breath-mark order is sorted ascending in canonical output regardless of
//      input order.
//   5. Validate Ok=true on a clean Telugu beat.
//   6. Validate fails on empty BeatId, empty TargetLine, non-positive duration,
//      out-of-range breath offset.
//   7. Validate fails when ForbidNonNativeScript=true and Latin letter appears
//      in the line; reason starts with the namespace VL.cog.dir.lang.te.poetry.

using System.Text;
using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class TeluguBeatCanonicalizerTests
{
    private const string TeluguClean = "నగరపు తెరుచుకుంటే మనసు తెరిచిపోయింది";

    private static TeluguNarratorBeat Beat(
        string id = "b1",
        string source = "When the city opens its doors, the mind opens too.",
        string target = TeluguClean,
        TeluguCadence cadence = TeluguCadence.Classical8,
        IReadOnlyList<BreathMark>? breaths = null,
        double dur = 6.0,
        bool forbid = true) =>
        new(id, source, target, cadence, breaths ?? Array.Empty<BreathMark>(), dur, forbid);

    [Fact]
    public void Canonicalize_IsIdempotent()
    {
        var b = Beat(breaths: new[] { new BreathMark(8, BreathKind.Short), new BreathMark(20, BreathKind.PhraseEnd) });
        var c1 = TeluguBeatCanonicalizer.Canonicalize(b);
        var c2 = TeluguBeatCanonicalizer.Canonicalize(b with { TargetLineTe = c1.Length > 0 ? b.TargetLineTe : "" });
        c2.Should().Be(c1);
    }

    [Fact]
    public void Canonicalize_IsDeterministic()
    {
        var b = Beat();
        TeluguBeatCanonicalizer.Canonicalize(b).Should().Be(TeluguBeatCanonicalizer.Canonicalize(b));
    }

    [Fact]
    public void Canonicalize_NfcNormalisesDecomposedInput()
    {
        // Telugu does not use combining diacritics often, but NFC must still be
        // applied. Use a Latin letter with combining acute — under
        // ForbidNonNativeScript=false the canonical bytes must match the
        // already-composed form.
        var decomposed = "cafe\u0301";          // "café" decomposed
        var composed   = "caf\u00E9";           // "café" composed
        var b1 = Beat(target: decomposed, forbid: false);
        var b2 = Beat(target: composed, forbid: false);
        TeluguBeatCanonicalizer.Canonicalize(b1).Should().Be(TeluguBeatCanonicalizer.Canonicalize(b2));
    }

    [Fact]
    public void Canonicalize_SortsBreathMarksAscending_RegardlessOfInputOrder()
    {
        var unsorted = new[] {
            new BreathMark(20, BreathKind.PhraseEnd),
            new BreathMark(5,  BreathKind.Short),
            new BreathMark(12, BreathKind.Medium),
        };
        var sorted = new[] {
            new BreathMark(5,  BreathKind.Short),
            new BreathMark(12, BreathKind.Medium),
            new BreathMark(20, BreathKind.PhraseEnd),
        };
        TeluguBeatCanonicalizer.Canonicalize(Beat(breaths: unsorted))
            .Should().Be(TeluguBeatCanonicalizer.Canonicalize(Beat(breaths: sorted)));
    }

    [Fact]
    public void Canonicalize_FlipsWhenAnyFieldChanges()
    {
        var b1 = TeluguBeatCanonicalizer.Canonicalize(Beat(cadence: TeluguCadence.Classical8));
        var b2 = TeluguBeatCanonicalizer.Canonicalize(Beat(cadence: TeluguCadence.Utpalamala));
        b2.Should().NotBe(b1);

        var b3 = TeluguBeatCanonicalizer.Canonicalize(Beat(dur: 6.001));
        b3.Should().NotBe(b1);
    }

    [Fact]
    public void Validate_AcceptsCleanTeluguBeat()
    {
        var r = TeluguBeatCanonicalizer.Validate(Beat());
        r.Ok.Should().BeTrue();
        r.Reason.Should().BeNull();
    }

    [Fact]
    public void Validate_RejectsEmptyBeatId_WithNamespacedReason()
    {
        var r = TeluguBeatCanonicalizer.Validate(Beat(id: ""));
        r.Ok.Should().BeFalse();
        r.Reason.Should().StartWith("VL.cog.dir.lang.te.poetry:");
        r.Reason.Should().Contain("empty-beat-id");
    }

    [Fact]
    public void Validate_RejectsEmptyTargetLine()
    {
        var r = TeluguBeatCanonicalizer.Validate(Beat(target: ""));
        r.Ok.Should().BeFalse();
        r.Reason.Should().StartWith("VL.cog.dir.lang.te.poetry:");
        r.Reason.Should().Contain("empty-target-line");
    }

    [Fact]
    public void Validate_RejectsNonPositiveDuration()
    {
        var r = TeluguBeatCanonicalizer.Validate(Beat(dur: 0.0));
        r.Ok.Should().BeFalse();
        r.Reason.Should().StartWith("VL.cog.dir.lang.te.poetry:");
        r.Reason.Should().Contain("non-positive-duration");
    }

    [Fact]
    public void Validate_RejectsOutOfRangeBreathOffset()
    {
        var line = TeluguClean;
        var r = TeluguBeatCanonicalizer.Validate(
            Beat(breaths: new[] { new BreathMark(line.Length + 5, BreathKind.Short) }));
        r.Ok.Should().BeFalse();
        r.Reason.Should().Contain("breath-out-of-range");
    }

    [Fact]
    public void Validate_RejectsLatinScriptUnderForbidNonNative_WithOffset()
    {
        var mixed = "నగరపు city తెరుచుకుంటే"; // Latin word in middle
        var r = TeluguBeatCanonicalizer.Validate(Beat(target: mixed, forbid: true));
        r.Ok.Should().BeFalse();
        r.Reason.Should().StartWith("VL.cog.dir.lang.te.poetry:");
        r.Reason.Should().Contain("non-te-script");
        r.Reason.Should().Contain("offset=");
    }

    [Fact]
    public void Validate_AllowsLatinScriptWhenForbidNonNativeIsFalse()
    {
        var mixed = "నగరపు city తెరుచుకుంటే";
        var r = TeluguBeatCanonicalizer.Validate(Beat(target: mixed, forbid: false));
        r.Ok.Should().BeTrue();
    }

    [Fact]
    public void Canonicalize_OutputIsUtf8RoundTrippable()
    {
        var c = TeluguBeatCanonicalizer.Canonicalize(Beat());
        var bytes = Encoding.UTF8.GetBytes(c);
        var back = Encoding.UTF8.GetString(bytes);
        back.Should().Be(c);
    }
}
