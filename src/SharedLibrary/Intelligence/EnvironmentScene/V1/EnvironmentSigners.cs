// Bharat Cinema OS · Tier 6.2 · Stream04 Environment GN+ENS signers.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Performance.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.EnvironmentScene.V1;

public static class GeometryNodesSceneSigner
{
    public const string Ns = "cinema.environment.gn.scene";

    public static GeometryNodesScene Mint(
        TerrainArchetypeId terrain,
        long seed,
        IReadOnlyList<GnPropPlacement> placements,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (!Enum.IsDefined(typeof(TerrainArchetypeId), terrain))
            throw new InvalidOperationException(Reason($"terrain-undef|{terrain}"));
        if (seed < 0) throw new InvalidOperationException(Reason($"seed-negative|{seed}"));
        if (placements is null || placements.Count < GeometryNodesScene.MinPlacements)
            throw new InvalidOperationException(Reason($"placement-count|{placements?.Count ?? 0}"));
        if (placements.Count > GeometryNodesScene.MaxPlacements)
            throw new InvalidOperationException(Reason($"placement-count-too-many|{placements.Count}"));

        // Canonical sort: (ClassOrdinal, InstanceIndex).
        var sorted = placements
            .OrderBy(p => p.ClassOrdinal)
            .ThenBy(p => p.InstanceIndex)
            .ToList();

        var seenKey = new HashSet<(int, int)>();
        foreach (var p in sorted)
        {
            if (!Enum.IsDefined(typeof(PropClass), p.Class))
                throw new InvalidOperationException(Reason($"prop-class-undef|{p.Class}"));
            if (p.ClassOrdinal != (int)p.Class)
                throw new InvalidOperationException(Reason($"prop-class-ordinal-mismatch|{p.Class}|{p.ClassOrdinal}"));
            if (p.InstanceIndex < 0)
                throw new InvalidOperationException(Reason($"instance-index-negative|{p.InstanceIndex}"));
            if (!seenKey.Add((p.ClassOrdinal, p.InstanceIndex)))
                throw new InvalidOperationException(Reason($"duplicate-instance|{p.Class}|{p.InstanceIndex}"));
            foreach (var v in new[] { p.PositionX, p.PositionY, p.PositionZ })
            {
                if (double.IsNaN(v) || double.IsInfinity(v))
                    throw new InvalidOperationException(Reason($"position-not-finite|{v}"));
                if (v < GnPropPlacement.PositionMin || v > GnPropPlacement.PositionMax)
                    throw new InvalidOperationException(Reason($"position-oor|{v}"));
            }
            if (double.IsNaN(p.YawRadians) || double.IsInfinity(p.YawRadians))
                throw new InvalidOperationException(Reason($"yaw-not-finite|{p.YawRadians}"));
            if (p.Scale < GnPropPlacement.ScaleMin || p.Scale > GnPropPlacement.ScaleMax)
                throw new InvalidOperationException(Reason($"scale-oor|{p.Scale}"));
        }

        var draft = new GeometryNodesScene(
            Schema:              GeometryNodesScene.SchemaTag,
            Terrain:             terrain,
            TerrainOrdinal:      (int)terrain,
            Seed:                seed,
            Placements:          sorted,
            SceneHashBlake2bHex: "",
            SignatureHex:        "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            SceneHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(GeometryNodesScene s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != GeometryNodesScene.SchemaTag) return false;
        if (!Enum.IsDefined(typeof(TerrainArchetypeId), s.Terrain)) return false;
        if (s.TerrainOrdinal != (int)s.Terrain) return false;
        if (s.Placements is null || s.Placements.Count < GeometryNodesScene.MinPlacements) return false;
        if (s.Placements.Count > GeometryNodesScene.MaxPlacements) return false;
        // Verify canonical sort.
        int prevClass = -1, prevIdx = -1;
        var seenKey = new HashSet<(int, int)>();
        foreach (var p in s.Placements)
        {
            if (!Enum.IsDefined(typeof(PropClass), p.Class)) return false;
            if (p.ClassOrdinal != (int)p.Class) return false;
            if (p.ClassOrdinal < prevClass) return false;
            if (p.ClassOrdinal == prevClass && p.InstanceIndex <= prevIdx) return false;
            if (!seenKey.Add((p.ClassOrdinal, p.InstanceIndex))) return false;
            if (p.Scale < GnPropPlacement.ScaleMin || p.Scale > GnPropPlacement.ScaleMax) return false;
            prevClass = p.ClassOrdinal; prevIdx = p.InstanceIndex;
        }
        var draft = s with { SceneHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.SceneHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(GeometryNodesScene s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  s.Schema);
            w.WriteNumber("terrain", s.TerrainOrdinal);
            w.WriteNumber("seed",    s.Seed);
            w.WriteStartArray("p");
            foreach (var p in s.Placements)
            {
                w.WriteStartArray();
                w.WriteNumberValue(p.ClassOrdinal);
                w.WriteNumberValue(p.InstanceIndex);
                w.WriteNumberValue(p.PositionX);
                w.WriteNumberValue(p.PositionY);
                w.WriteNumberValue(p.PositionZ);
                w.WriteNumberValue(p.YawRadians);
                w.WriteNumberValue(p.Scale);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class EnvironmentNarrativeSnapshotSigner
{
    public const string Ns = "cinema.environment.ens";

    public static EnvironmentNarrativeSnapshot Bind(
        string beatId,
        LokaAnchor anchor,
        BrfActivation activation,
        GeometryNodesScene scene,
        IReadOnlyList<BodyPoseChannel> poseHookChannels,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-blank"));
        if (anchor is null) throw new InvalidOperationException(Reason("anchor-null"));
        if (activation is null) throw new InvalidOperationException(Reason("activation-null"));
        if (scene is null) throw new InvalidOperationException(Reason("scene-null"));
        if (poseHookChannels is null || poseHookChannels.Count == 0)
            throw new InvalidOperationException(Reason("pose-hooks-empty"));

        if (!LokaAnchorSigner.Verify(anchor, eExp, n))
            throw new InvalidOperationException(Reason("anchor-unverified"));
        if (!BrfActivationKernel.Verify(activation, eExp, n))
            throw new InvalidOperationException(Reason("activation-unverified"));
        if (!GeometryNodesSceneSigner.Verify(scene, eExp, n))
            throw new InvalidOperationException(Reason("scene-unverified"));

        if (activation.AnchorRef != anchor.Loka)
            throw new InvalidOperationException(Reason($"activation-anchor-mismatch|act={activation.AnchorRef}|anchor={anchor.Loka}"));

        // Pose-hook channel canonicalization + uniqueness + range.
        var ordSeen = new HashSet<int>();
        foreach (var c in poseHookChannels)
        {
            if (!Enum.IsDefined(typeof(BodyPoseChannel), c))
                throw new InvalidOperationException(Reason($"pose-hook-undef|{c}"));
            if (!ordSeen.Add((int)c))
                throw new InvalidOperationException(Reason($"pose-hook-duplicate|{c}"));
        }
        if (ordSeen.Count > EnvironmentNarrativeSnapshot.PoseChannelCount)
            throw new InvalidOperationException(Reason($"pose-hook-overflow|{ordSeen.Count}"));

        var sortedHooks = poseHookChannels.OrderBy(c => (int)c).ToList();
        var sortedHookOrdinals = sortedHooks.Select(c => (int)c).ToList();

        var reasons = new List<string>
        {
            $"{Ns}/anchor={anchor.AnchorHashBlake2bHex}|loka={anchor.Loka}",
            $"{Ns}/activation={activation.CanonicalHashBlake2bHex}|mode={activation.Mode}",
            $"{Ns}/scene={scene.SceneHashBlake2bHex}|terrain={scene.Terrain}|seed={scene.Seed}|props={scene.Placements.Count}",
            $"{Ns}/hooks={sortedHooks.Count}|ords=[{string.Join(",", sortedHookOrdinals)}]",
        };

        var draft = new EnvironmentNarrativeSnapshot(
            Schema:                  EnvironmentNarrativeSnapshot.SchemaTag,
            BeatId:                  beatId,
            AnchorRef:               anchor.Loka,
            AnchorHashHex:           anchor.AnchorHashBlake2bHex,
            ActivationHashHex:       activation.CanonicalHashBlake2bHex,
            Mode:                    activation.Mode,
            ModeOrdinal:             (int)activation.Mode,
            SceneHashHex:            scene.SceneHashBlake2bHex,
            PoseHookChannels:        sortedHooks,
            PoseHookChannelOrdinals: sortedHookOrdinals,
            ReasonTrace:             reasons,
            SnapshotHashBlake2bHex:  "",
            SignatureHex:            "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            SnapshotHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EnvironmentNarrativeSnapshot s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != EnvironmentNarrativeSnapshot.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(s.BeatId)) return false;
        if (s.ReasonTrace is null || s.ReasonTrace.Count < EnvironmentNarrativeSnapshot.MinReasonTraceCount) return false;
        if (s.PoseHookChannels is null || s.PoseHookChannels.Count == 0) return false;
        if (s.PoseHookChannels.Count != s.PoseHookChannelOrdinals?.Count) return false;
        if (s.ModeOrdinal != (int)s.Mode) return false;
        int prev = -1;
        var seen = new HashSet<int>();
        for (int i = 0; i < s.PoseHookChannels.Count; i++)
        {
            var c = s.PoseHookChannels[i];
            if (!Enum.IsDefined(typeof(BodyPoseChannel), c)) return false;
            if (s.PoseHookChannelOrdinals[i] != (int)c) return false;
            if ((int)c <= prev) return false;
            if (!seen.Add((int)c)) return false;
            prev = (int)c;
        }
        var draft = s with { SnapshotHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.SnapshotHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(EnvironmentNarrativeSnapshot s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     s.Schema);
            w.WriteString("beat",       s.BeatId);
            w.WriteNumber("anchorRef",  (int)s.AnchorRef);
            w.WriteString("anchor",     s.AnchorHashHex);
            w.WriteString("act",        s.ActivationHashHex);
            w.WriteNumber("mode",       s.ModeOrdinal);
            w.WriteString("scene",      s.SceneHashHex);
            w.WriteStartArray("hooks");
            foreach (var o in s.PoseHookChannelOrdinals) w.WriteNumberValue(o);
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in s.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
