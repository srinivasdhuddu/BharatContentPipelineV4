// Bharat Cinema OS · Tier 5b · BgmService EmergentScoreConsumer.
//
// === ADDITIVE WIRING — Law 15 ===
//
// Existing services (PixabayMusicService, LocalMusicLibraryService) are
// stock-library lookup and remain UNTOUCHED per brother's E38 directive
// and Law 15.
//
// This consumer is the additive substrate \u2192 service bridge: it accepts
// a signed EmotionalScoreDirective from the kernel (E38) and emits a
// stable directive descriptor that downstream HTTP / queue handlers can
// route to the symbolic synth + timbre layers when those are wired.
//
// Stage-1 (now): exposes pure-function ToDescriptor() + Verify() helpers
// that the controller plumbing can call. No runtime IO, no audio render
// in this layer (Stage-2 work).

using System;
using System.Numerics;
using SharedLibrary.Intelligence.EmergentScore.V1;

namespace BgmService.Services;

public interface IEmergentScoreConsumer
{
    EmergentScoreDescriptor Accept(EmotionalScoreDirective dir);
    bool                    Verify(EmotionalScoreDirective dir);
}

/// <summary>
/// Stable wire-format the controller / queue handler can serialise. Does
/// not contain any signing key material — just the verified directive
/// projection.
/// </summary>
public sealed record EmergentScoreDescriptor(
    string BeatId,
    int    AnchorOrdinal,
    int    GenreOrdinal,
    int    DominantRasaOrdinal,
    int    RagaOrdinal,
    int    TalaOrdinal,
    int    LeadInstrumentOrdinal,
    int    AttackMs,
    int    SustainMs,
    int    ReleaseMs,
    double DynamicRange,
    int    TempoBpm,
    string DirectiveHashBlake2bHex);

public sealed class EmergentScoreConsumer : IEmergentScoreConsumer
{
    // Charter RSA exponent + modulus injected by composition root. The
    // consumer never holds the private signing exponent — verify-only.
    private readonly BigInteger _e;
    private readonly BigInteger _n;

    public EmergentScoreConsumer(BigInteger eExp, BigInteger n)
    {
        _e = eExp;
        _n = n;
    }

    public EmergentScoreDescriptor Accept(EmotionalScoreDirective dir)
    {
        if (dir is null) throw new ArgumentNullException(nameof(dir));
        if (!Verify(dir)) throw new InvalidOperationException("cinema.score.emergent.consumer/directive-unverified");
        return new EmergentScoreDescriptor(
            BeatId:                  dir.BeatId,
            AnchorOrdinal:           (int)dir.AnchorRef,
            GenreOrdinal:            (int)dir.Genre,
            DominantRasaOrdinal:     (int)dir.DominantRasa,
            RagaOrdinal:             (int)dir.Raga,
            TalaOrdinal:             (int)dir.Tala,
            LeadInstrumentOrdinal:   (int)dir.LeadInstrument,
            AttackMs:                dir.Envelope.AttackMs,
            SustainMs:               dir.Envelope.SustainMs,
            ReleaseMs:               dir.Envelope.ReleaseMs,
            DynamicRange:            dir.Envelope.DynamicRange,
            TempoBpm:                dir.Envelope.TempoBpm,
            DirectiveHashBlake2bHex: dir.DirectiveHashBlake2bHex);
    }

    public bool Verify(EmotionalScoreDirective dir) => EmergentScoreEngine.Verify(dir, _e, _n);
}
