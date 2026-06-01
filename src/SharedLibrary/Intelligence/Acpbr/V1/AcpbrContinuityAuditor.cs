// Bharat Cinema OS · Tier 10.5 · Continuity Auditor.
// Reads a verified AcpbrMovieDeliveryManifest (we need V5+Render+Audio for
// the inspection but the manifest already hash-links them), inspects each
// (i,i+1) transition, emits typed flags. Severity counts let the
// distribution gate decide policy (e.g. refuse hard>0).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrContinuityAuditor
{
    public const string Ns = "cinema.acpbr.continuity";

    public static AcpbrContinuityReport Audit(
        AcpbrMovieDeliveryManifest      manifest,
        AcpbrRenderInstructionPacket    render,
        AcpbrWorldFogDirectivePacket    fog,
        AcpbrAudioScoreDirectivePacket  audio,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (manifest is null) throw new InvalidOperationException(Reason("manifest-null"));
        if (render   is null) throw new InvalidOperationException(Reason("render-null"));
        if (fog      is null) throw new InvalidOperationException(Reason("fog-null"));
        if (audio    is null) throw new InvalidOperationException(Reason("audio-null"));
        if (!AcpbrMovieDeliveryManifestComposer.Verify(manifest, eExp, n))
            throw new InvalidOperationException(Reason("manifest-unverified"));
        if (!AcpbrRenderInstructionTranslator.Verify(render, eExp, n))
            throw new InvalidOperationException(Reason("render-unverified"));
        if (!AcpbrWorldFogDirectiveComposer.Verify(fog, eExp, n))
            throw new InvalidOperationException(Reason("fog-unverified"));
        if (!AcpbrAudioScoreDirectiveComposer.Verify(audio, eExp, n))
            throw new InvalidOperationException(Reason("audio-unverified"));
        if (manifest.RenderPacketHashHex != render.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|render"));
        if (manifest.FogPacketHashHex    != fog.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|fog"));
        if (manifest.AudioScoreHashHex   != audio.PacketHashBlake2bHex)
            throw new InvalidOperationException(Reason("link|audio"));

        var flags = new List<AcpbrContinuityFlag>();
        long transitions = Math.Max(0, manifest.BeatCount - 1);
        for (int i = 0; i < transitions; i++)
        {
            int j = i + 1;
            var ri = render.Instructions[i]; var rj = render.Instructions[j];
            var fi = fog.Directives[i];      var fj = fog.Directives[j];
            var ai = audio.Directives[i];    var aj = audio.Directives[j];

            // tempo (frame-duration is monotonic-inverse of tempo, both audited)
            AddDeltaFlag(flags, i, j, "tempo", ai.TempoMultiplier, aj.TempoMultiplier,
                AcpbrContinuityReport.TempoWarnDelta, AcpbrContinuityReport.TempoHardDelta);
            AddDeltaFlag(flags, i, j, "bloom", ri.BloomStrength, rj.BloomStrength,
                AcpbrContinuityReport.BloomWarnDelta, AcpbrContinuityReport.BloomHardDelta);
            AddDeltaFlag(flags, i, j, "warmth", ri.WorldAmbientWarmth, rj.WorldAmbientWarmth,
                AcpbrContinuityReport.WarmthWarnDelta, AcpbrContinuityReport.WarmthHardDelta);
            AddDeltaFlag(flags, i, j, "shake", ri.CameraShakeAmplitude, rj.CameraShakeAmplitude,
                AcpbrContinuityReport.ShakeWarnDelta, AcpbrContinuityReport.ShakeHardDelta);
            AddDeltaFlag(flags, i, j, "audio-key", ai.KeyShiftSemitones, aj.KeyShiftSemitones,
                AcpbrContinuityReport.AudioKeyWarnDelta, AcpbrContinuityReport.AudioKeyHardDelta);

            // fog-mode whiplash
            string flip = $"{fi.Mode}->{fj.Mode}";
            string? sev = flip == AcpbrContinuityReport.ModeFlipHard ? "hard"
                        : flip == AcpbrContinuityReport.ModeFlipWarn ? "warn"
                        : null;
            if (sev is not null)
                flags.Add(new AcpbrContinuityFlag(i, j, "fog-mode", BucketIndex(fi.Mode), BucketIndex(fj.Mode),
                    BucketIndex(fj.Mode) - BucketIndex(fi.Mode), sev));
        }

        int info = 0, warn = 0, hard = 0;
        foreach (var f in flags)
        {
            if      (f.Severity == "info") info++;
            else if (f.Severity == "warn") warn++;
            else if (f.Severity == "hard") hard++;
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={manifest.MovieId}|beats={manifest.BeatCount}|transitions={transitions}",
            $"{Ns}/manifest={manifest.ManifestHashBlake2bHex}",
            $"{Ns}/severity=info:{info}|warn:{warn}|hard:{hard}",
            $"{Ns}/thresholds=tempo:{AcpbrContinuityReport.TempoWarnDelta}/{AcpbrContinuityReport.TempoHardDelta}|bloom:{AcpbrContinuityReport.BloomWarnDelta}/{AcpbrContinuityReport.BloomHardDelta}",
        };

        var draft = new AcpbrContinuityReport(
            Schema:                        AcpbrContinuityReport.SchemaTag,
            MovieId:                       manifest.MovieId,
            BeatCount:                     manifest.BeatCount,
            TransitionCount:               transitions,
            InfoFlagCount:                 info,
            WarnFlagCount:                 warn,
            HardFlagCount:                 hard,
            Flags:                         flags,
            ReasonTrace:                   reasons,
            SourceDeliveryManifestHashHex: manifest.ManifestHashBlake2bHex,
            ReportHashBlake2bHex:          "",
            SignatureHex:                  "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReportHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrContinuityReport r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != AcpbrContinuityReport.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(r.MovieId)) return false;
        if (r.BeatCount < 0 || r.TransitionCount < 0) return false;
        if (r.TransitionCount != Math.Max(0, r.BeatCount - 1)) return false;
        if (r.InfoFlagCount < 0 || r.WarnFlagCount < 0 || r.HardFlagCount < 0) return false;
        if (r.Flags is null) return false;
        if (r.InfoFlagCount + r.WarnFlagCount + r.HardFlagCount != r.Flags.Count) return false;
        if (r.ReasonTrace is null || r.ReasonTrace.Count < AcpbrContinuityReport.MinReasonTraceCount) return false;
        if (r.SourceDeliveryManifestHashHex?.Length != AcpbrContinuityReport.HashHexBytes) return false;
        if (r.ReportHashBlake2bHex?.Length          != AcpbrContinuityReport.HashHexBytes) return false;
        foreach (var f in r.Flags)
        {
            if (f is null) return false;
            if (f.ToBeat != f.FromBeat + 1) return false;
            if (f.Severity != "info" && f.Severity != "warn" && f.Severity != "hard") return false;
        }
        var draft = r with { ReportHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReportHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static void AddDeltaFlag(List<AcpbrContinuityFlag> flags,
        int i, int j, string axis, double a, double b, double warn, double hard)
    {
        double delta = Math.Abs(b - a);
        if (delta >= hard) flags.Add(new AcpbrContinuityFlag(i, j, axis, a, b, b - a, "hard"));
        else if (delta >= warn) flags.Add(new AcpbrContinuityFlag(i, j, axis, a, b, b - a, "warn"));
    }

    private static double BucketIndex(string mode) => mode switch
    {
        "off" => 0, "haze" => 1, "soft" => 2, "heavy" => 3, _ => -1,
    };

    private static byte[] Canonical(AcpbrContinuityReport r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     r.Schema);
            w.WriteString("movie",      r.MovieId);
            w.WriteNumber("beats",      r.BeatCount);
            w.WriteNumber("trans",      r.TransitionCount);
            w.WriteNumber("info",       r.InfoFlagCount);
            w.WriteNumber("warn",       r.WarnFlagCount);
            w.WriteNumber("hard",       r.HardFlagCount);
            w.WriteString("manifest",   r.SourceDeliveryManifestHashHex);
            w.WriteStartArray("flags");
            foreach (var f in r.Flags)
            {
                w.WriteStartObject();
                w.WriteNumber("a",   f.FromBeat);
                w.WriteNumber("b",   f.ToBeat);
                w.WriteString("ax",  f.Axis);
                w.WriteString("av",  f.FromValue.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("bv",  f.ToValue.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("dv",  f.Delta.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("sev", f.Severity);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var s in r.ReasonTrace) w.WriteStringValue(s);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
