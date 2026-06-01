// Bharat Cinema OS · E49 — Cultural Continuity Governor (CCG).
// Per-nativity drift gate: given a baseline-lane MusicCue/VfxCue/ENS
// snapshot and a proposed Vn+1 snapshot, computes drift across
// {audio-mode, vfx-symbol-set, color-temp, performance-pacing} and
// emits a signed verdict {ok|warn|veto} with the drift values that
// triggered it. Distinct from Erse (possibility exploration, axis under
// E49 but multiverse-search-only) — this is the GOVERNOR that vetoes
// drift that would mis-cast the lane.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ccg.V1;

public sealed record CulturalContinuityClaim(
    string Schema,
    int LaneOrdinal,
    string LaneTag,
    string BeatIdFrom,
    string BeatIdTo,
    double AudioModeDrift,        // [0,1]
    double VfxSymbolSetDrift,     // [0,1]
    double ColorTempDriftK,       // raw Kelvin |delta|, 0..10000 K
    double PerformancePacingDrift,// [0,1]
    string Verdict,               // "ok" | "warn" | "veto"
    IReadOnlyList<string> ReasonTrace,
    string ClaimHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ccg.continuity.v1";
    public static readonly IReadOnlyList<string> ValidVerdicts = new[]{"ok","warn","veto"};
    public const double WarnAnyAxis = 0.30;   // any unit-drift over 0.30 → warn
    public const double VetoAnyAxis = 0.55;   // any unit-drift over 0.55 → veto
    public const double WarnColorK  = 1500.0; // |ΔK| > 1500 → warn
    public const double VetoColorK  = 3000.0; // |ΔK| > 3000 → veto
}

public static class CulturalContinuityGovernor
{
    public const string Ns = "cinema.ccg.continuity";

    public static CulturalContinuityClaim Govern(
        NativityLane lane,
        string beatIdFrom, string beatIdTo,
        double audioModeFrom, double audioModeTo,
        double vfxSymbolFrom, double vfxSymbolTo,
        double colorKelvinFrom, double colorKelvinTo,
        double pacingFrom, double pacingTo,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(beatIdFrom)) throw new InvalidOperationException(Reason("beat-from-empty"));
        if (string.IsNullOrWhiteSpace(beatIdTo))   throw new InvalidOperationException(Reason("beat-to-empty"));
        if (beatIdFrom == beatIdTo)                throw new InvalidOperationException(Reason("beat-from-equals-to"));
        AssertUnit(audioModeFrom, "audio-mode-from"); AssertUnit(audioModeTo, "audio-mode-to");
        AssertUnit(vfxSymbolFrom, "vfx-symbol-from"); AssertUnit(vfxSymbolTo, "vfx-symbol-to");
        AssertUnit(pacingFrom, "pacing-from");        AssertUnit(pacingTo, "pacing-to");
        AssertColorK(colorKelvinFrom, "color-from");  AssertColorK(colorKelvinTo, "color-to");

        double dAudio   = Math.Abs(audioModeTo - audioModeFrom);
        double dVfx     = Math.Abs(vfxSymbolTo - vfxSymbolFrom);
        double dColor   = Math.Abs(colorKelvinTo - colorKelvinFrom);
        double dPacing  = Math.Abs(pacingTo - pacingFrom);

        // Determine verdict; veto takes precedence over warn.
        bool veto = dAudio >= CulturalContinuityClaim.VetoAnyAxis
                 || dVfx   >= CulturalContinuityClaim.VetoAnyAxis
                 || dPacing>= CulturalContinuityClaim.VetoAnyAxis
                 || dColor >= CulturalContinuityClaim.VetoColorK;
        bool warn = !veto && (dAudio >= CulturalContinuityClaim.WarnAnyAxis
                           || dVfx   >= CulturalContinuityClaim.WarnAnyAxis
                           || dPacing>= CulturalContinuityClaim.WarnAnyAxis
                           || dColor >= CulturalContinuityClaim.WarnColorK);

        string verdict = veto ? "veto" : warn ? "warn" : "ok";

        var reasons = new List<string>(6)
        {
            $"{Ns}/lane={lane.Tag()}",
            $"{Ns}/audio-drift={dAudio.ToString("F4", CultureInfo.InvariantCulture)}",
            $"{Ns}/vfx-drift={dVfx.ToString("F4", CultureInfo.InvariantCulture)}",
            $"{Ns}/color-drift-k={dColor.ToString("F1", CultureInfo.InvariantCulture)}",
            $"{Ns}/pacing-drift={dPacing.ToString("F4", CultureInfo.InvariantCulture)}",
            $"{Ns}/verdict={verdict}",
        };

        var claim = new CulturalContinuityClaim(
            Schema: CulturalContinuityClaim.SchemaTag,
            LaneOrdinal: (int)lane,
            LaneTag: lane.Tag(),
            BeatIdFrom: beatIdFrom,
            BeatIdTo: beatIdTo,
            AudioModeDrift: dAudio,
            VfxSymbolSetDrift: dVfx,
            ColorTempDriftK: dColor,
            PerformancePacingDrift: dPacing,
            Verdict: verdict,
            ReasonTrace: reasons,
            ClaimHashBlake2b: "",
            SignatureHex: "");

        return Sign(claim, d, n);
    }

    public static bool Verify(CulturalContinuityClaim c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (c.Schema != CulturalContinuityClaim.SchemaTag) return false;
        if (string.IsNullOrEmpty(c.ClaimHashBlake2b) || string.IsNullOrEmpty(c.SignatureHex)) return false;
        if (!CulturalContinuityClaim.ValidVerdicts.Contains(c.Verdict)) return false;
        if (c.ReasonTrace is null || c.ReasonTrace.Count < 3) return false;
        if (c.LaneOrdinal < 1 || c.LaneOrdinal > NativityLaneExtensions.ExpectedCount) return false;

        // Re-run verdict math to detect forged verdicts.
        string expectedVerdict;
        {
            bool veto = c.AudioModeDrift >= CulturalContinuityClaim.VetoAnyAxis
                     || c.VfxSymbolSetDrift >= CulturalContinuityClaim.VetoAnyAxis
                     || c.PerformancePacingDrift >= CulturalContinuityClaim.VetoAnyAxis
                     || c.ColorTempDriftK >= CulturalContinuityClaim.VetoColorK;
            bool warn = !veto && (c.AudioModeDrift >= CulturalContinuityClaim.WarnAnyAxis
                               || c.VfxSymbolSetDrift >= CulturalContinuityClaim.WarnAnyAxis
                               || c.PerformancePacingDrift >= CulturalContinuityClaim.WarnAnyAxis
                               || c.ColorTempDriftK >= CulturalContinuityClaim.WarnColorK);
            expectedVerdict = veto ? "veto" : warn ? "warn" : "ok";
        }
        if (c.Verdict != expectedVerdict) return false;

        var bytes = Canonical(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.ClaimHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static CulturalContinuityClaim Sign(CulturalContinuityClaim c, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            ClaimHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(CulturalContinuityClaim c)
    {
        var stripped = c with { ClaimHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteNumber("laneOrdinal", stripped.LaneOrdinal);
            w.WriteString("laneTag", stripped.LaneTag);
            w.WriteString("beatFrom", stripped.BeatIdFrom);
            w.WriteString("beatTo", stripped.BeatIdTo);
            w.WriteString("audioDrift", stripped.AudioModeDrift.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("vfxDrift", stripped.VfxSymbolSetDrift.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("colorDriftK", stripped.ColorTempDriftK.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("pacingDrift", stripped.PerformancePacingDrift.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("verdict", stripped.Verdict);
            w.WriteStartArray("reasonTrace");
            foreach (var r in stripped.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static void AssertUnit(double v, string axis)
    {
        if (!double.IsFinite(v) || v < 0.0 || v > 1.0)
            throw new InvalidOperationException(Reason($"{axis}-oor:{v.ToString("F4", CultureInfo.InvariantCulture)}"));
    }
    private static void AssertColorK(double v, string axis)
    {
        if (!double.IsFinite(v) || v < 1500.0 || v > 12000.0)
            throw new InvalidOperationException(Reason($"{axis}-kelvin-oor:{v.ToString("F1", CultureInfo.InvariantCulture)}"));
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
