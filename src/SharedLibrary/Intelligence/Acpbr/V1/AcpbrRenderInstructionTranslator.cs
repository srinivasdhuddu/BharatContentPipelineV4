// Bharat Cinema OS · Tier 9.1 · ACPBR Render-Instruction Translator.
// Closed-form translator: signed AcpbrPhysicsBeyondRealismField[] + signed
// AcpbrRegenStrategyPlan -> signed AcpbrRenderInstructionPacket.
// Render-engine parameter mapping (locked):
//   FrameDurationMultiplier = time-dilation                                   [0.25, 4.0]
//   BloomStrength           = clamp(light-sanctity * 2.0, [0, 2])
//   WorldAmbientWarmth      = space-curvature                                 [-1, 1]
//   CameraShakeAmplitude    = clamp(chaos-order-balance * 0.5, [0, 0.5])
//   CameraDollyPullFactor   = gravity-bend                                    [0, 1]
//   SubjectScalePulseFactor = clamp(mass-emotion-coupling * 0.2, [0, 0.2])
// PrimaryAction + AdjunctActions mirrored from regen-plan entries.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Movie.V5;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public static class AcpbrRenderInstructionTranslator
{
    public const string Ns = "cinema.acpbr.render.packet";

    public static AcpbrRenderInstructionPacket Translate(
        MovieCompositionV5                              v5,
        IReadOnlyList<AcpbrPhysicsBeyondRealismField>   physics,
        AcpbrRegenStrategyPlan                          regen,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (v5      is null) throw new InvalidOperationException(Reason("v5-null"));
        if (physics is null) throw new InvalidOperationException(Reason("physics-null"));
        if (regen   is null) throw new InvalidOperationException(Reason("regen-null"));
        if (!MovieComposerV5.Verify(v5, eExp, n))
            throw new InvalidOperationException(Reason("v5-unverified"));
        if (!AcpbrRegenStrategyPlanner.Verify(regen, eExp, n))
            throw new InvalidOperationException(Reason("regen-unverified"));
        if (!string.Equals(regen.SourceMovieV5HashHex, v5.CompositionV5HashBlake2bHex, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("regen-v5-mismatch"));
        if (physics.Count != v5.BeatCount)
            throw new InvalidOperationException(Reason($"physics-count-mismatch|got={physics.Count}|expected={v5.BeatCount}"));
        if (regen.BeatCount != v5.BeatCount)
            throw new InvalidOperationException(Reason($"regen-count-mismatch|got={regen.BeatCount}|expected={v5.BeatCount}"));

        var instructions = new List<AcpbrRenderInstruction>((int)v5.BeatCount);
        for (int i = 0; i < v5.BeatCount; i++)
        {
            var p = physics[i];
            var e = regen.Entries[i];
            if (p is null) throw new InvalidOperationException(Reason($"physics-null|beat={i}"));
            if (!AcpbrPhysicsBeyondRealismProjector.Verify(p, eExp, n))
                throw new InvalidOperationException(Reason($"physics-unverified|beat={i}"));
            if (!string.Equals(p.FieldHashBlake2bHex, v5.AcpbrPhysicsHashes[i], StringComparison.Ordinal))
                throw new InvalidOperationException(Reason($"physics-hash-mismatch|beat={i}"));
            if (p.BeatId != i || e.BeatId != i)
                throw new InvalidOperationException(Reason($"beat-misalign|beat={i}"));

            double Field(string name) => p.Fields.First(f => f.Name == name).Value;
            var inst = new AcpbrRenderInstruction(
                BeatId:                  i,
                FrameDurationMultiplier: Clamp(Field("time-dilation"),         "FrameDurationMultiplier"),
                BloomStrength:           Clamp(Field("light-sanctity") * 2.0,  "BloomStrength"),
                WorldAmbientWarmth:      Clamp(Field("space-curvature"),       "WorldAmbientWarmth"),
                CameraShakeAmplitude:    Clamp(Field("chaos-order-balance") * 0.5, "CameraShakeAmplitude"),
                CameraDollyPullFactor:   Clamp(Field("gravity-bend"),          "CameraDollyPullFactor"),
                SubjectScalePulseFactor: Clamp(Field("mass-emotion-coupling") * 0.2, "SubjectScalePulseFactor"),
                PrimaryAction:           e.PrimaryAction,
                AdjunctActions:          e.AdjunctActions);
            instructions.Add(inst);
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={v5.MovieId}|beats={v5.BeatCount}",
            $"{Ns}/v5={v5.CompositionV5HashBlake2bHex}",
            $"{Ns}/regen={regen.PlanHashBlake2bHex}",
            $"{Ns}/translation=closed-form|deterministic=true",
        };

        var draft = new AcpbrRenderInstructionPacket(
            Schema:                   AcpbrRenderInstructionPacket.SchemaTag,
            MovieId:                  v5.MovieId,
            BeatCount:                v5.BeatCount,
            Instructions:             instructions,
            ReasonTrace:              reasons,
            SourceMovieV5HashHex:     v5.CompositionV5HashBlake2bHex,
            SourceRegenPlanHashHex:   regen.PlanHashBlake2bHex,
            PacketHashBlake2bHex:     "",
            SignatureHex:             "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            PacketHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AcpbrRenderInstructionPacket p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != AcpbrRenderInstructionPacket.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(p.MovieId)) return false;
        if (p.BeatCount < 0) return false;
        if (p.Instructions is null || p.Instructions.Count != p.BeatCount) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < AcpbrRenderInstructionPacket.MinReasonTraceCount) return false;
        if (p.SourceMovieV5HashHex?.Length   != AcpbrRenderInstructionPacket.HashHexBytes) return false;
        if (p.SourceRegenPlanHashHex?.Length != AcpbrRenderInstructionPacket.HashHexBytes) return false;
        if (p.PacketHashBlake2bHex?.Length   != AcpbrRenderInstructionPacket.HashHexBytes) return false;
        for (int i = 0; i < p.Instructions.Count; i++)
        {
            var ins = p.Instructions[i];
            if (ins is null) return false;
            if (ins.BeatId != i) return false;
            if (!InRange(ins.FrameDurationMultiplier, "FrameDurationMultiplier")) return false;
            if (!InRange(ins.BloomStrength,           "BloomStrength"))           return false;
            if (!InRange(ins.WorldAmbientWarmth,      "WorldAmbientWarmth"))      return false;
            if (!InRange(ins.CameraShakeAmplitude,    "CameraShakeAmplitude"))    return false;
            if (!InRange(ins.CameraDollyPullFactor,   "CameraDollyPullFactor"))   return false;
            if (!InRange(ins.SubjectScalePulseFactor, "SubjectScalePulseFactor")) return false;
            if (string.IsNullOrEmpty(ins.PrimaryAction)) return false;
            if (ins.AdjunctActions is null) return false;
        }
        var draft = p with { PacketHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PacketHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static bool InRange(double v, string param)
    {
        var (lo, hi) = AcpbrRenderInstructionPacket.RangeOf(param);
        return v >= lo && v <= hi;
    }

    private static double Clamp(double v, string param)
    {
        var (lo, hi) = AcpbrRenderInstructionPacket.RangeOf(param);
        return Math.Clamp(v, lo, hi);
    }

    private static byte[] Canonical(AcpbrRenderInstructionPacket p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", p.Schema);
            w.WriteString("movie",  p.MovieId);
            w.WriteNumber("beats",  p.BeatCount);
            w.WriteString("v5",     p.SourceMovieV5HashHex);
            w.WriteString("regen",  p.SourceRegenPlanHashHex);
            w.WriteStartArray("instructions");
            foreach (var ins in p.Instructions)
            {
                w.WriteStartObject();
                w.WriteNumber("beat",         ins.BeatId);
                w.WriteString("frame-dur",    ins.FrameDurationMultiplier.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("bloom",        ins.BloomStrength.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("warmth",       ins.WorldAmbientWarmth.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("shake",        ins.CameraShakeAmplitude.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("dolly",        ins.CameraDollyPullFactor.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("scale-pulse",  ins.SubjectScalePulseFactor.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteString("primary",      ins.PrimaryAction);
                w.WriteStartArray("adjuncts");
                foreach (var a in ins.AdjunctActions) w.WriteStringValue(a);
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in p.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
