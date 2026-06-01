// Bharat Cinema OS · Tier 5.7 · BRF Phase 31 — Resonance Kernel &
// Geodesic Generator. Pure-static, deterministic graph walk.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Brf.V1;

public static class BrfResonanceLinkSigner
{
    public const string Ns = "cinema.world.brf.resonance.link";

    public static double LinkStrength(BleedAmplitudes b)
    {
        var product = b.LightTemperatureGhost * b.ReverbTailEcho * b.SharedCostumeColor * b.MotifFragment;
        if (product <= 0.0) return 0.0;
        return Math.Pow(product, 0.25);
    }

    public static BrfResonanceLink Mint(
        LokaAnchorId source, LokaAnchorId target, BleedAmplitudes b,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (source == target) throw new InvalidOperationException(Reason("self-loop"));
        if (!Enum.IsDefined(typeof(LokaAnchorId), source)) throw new InvalidOperationException(Reason($"src-undef|{source}"));
        if (!Enum.IsDefined(typeof(LokaAnchorId), target)) throw new InvalidOperationException(Reason($"tgt-undef|{target}"));
        ValidateAmp(b);

        var strength = LinkStrength(b);
        var reasons = new List<string>
        {
            $"{Ns}/Light={b.LightTemperatureGhost:F4}",
            $"{Ns}/Reverb={b.ReverbTailEcho:F4}",
            $"{Ns}/Costume={b.SharedCostumeColor:F4}",
            $"{Ns}/Motif={b.MotifFragment:F4}",
            $"{Ns}/strength={strength:F4}",
        };
        var draft = new BrfResonanceLink(
            Schema:             BrfResonanceLink.SchemaTag,
            SourceAnchor:       source,
            TargetAnchor:       target,
            Amplitudes:         b,
            LinkStrength:       strength,
            ReasonTrace:        reasons,
            LinkHashBlake2bHex: "",
            SignatureHex:       "");
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            LinkHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BrfResonanceLink l, BigInteger eExp, BigInteger n)
    {
        if (l is null) return false;
        if (l.Schema != BrfResonanceLink.SchemaTag) return false;
        if (l.SourceAnchor == l.TargetAnchor) return false;
        if (!Enum.IsDefined(typeof(LokaAnchorId), l.SourceAnchor)) return false;
        if (!Enum.IsDefined(typeof(LokaAnchorId), l.TargetAnchor)) return false;
        try { ValidateAmp(l.Amplitudes); } catch { return false; }
        if (Math.Abs(LinkStrength(l.Amplitudes) - l.LinkStrength) > 1e-9) return false;
        if (l.ReasonTrace is null || l.ReasonTrace.Count < BrfResonanceLink.MinReasonTraceCount) return false;
        var draft = l with { LinkHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), l.LinkHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(l.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static void ValidateAmp(BleedAmplitudes b)
    {
        Check(b.LightTemperatureGhost, nameof(b.LightTemperatureGhost));
        Check(b.ReverbTailEcho,        nameof(b.ReverbTailEcho));
        Check(b.SharedCostumeColor,    nameof(b.SharedCostumeColor));
        Check(b.MotifFragment,         nameof(b.MotifFragment));
    }
    private static void Check(double v, string n)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) throw new InvalidOperationException(Reason($"{n}-not-finite"));
        if (v < BleedAmplitudes.Min || v > BleedAmplitudes.Max) throw new InvalidOperationException(Reason($"{n}-oor"));
    }

    private static byte[] Canonical(BrfResonanceLink l)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", l.Schema);
            w.WriteNumber("src", (int)l.SourceAnchor);
            w.WriteNumber("tgt", (int)l.TargetAnchor);
            w.WriteStartArray("amp");
            w.WriteNumberValue(l.Amplitudes.LightTemperatureGhost);
            w.WriteNumberValue(l.Amplitudes.ReverbTailEcho);
            w.WriteNumberValue(l.Amplitudes.SharedCostumeColor);
            w.WriteNumberValue(l.Amplitudes.MotifFragment);
            w.WriteEndArray();
            w.WriteNumber("strength", l.LinkStrength);
            w.WriteStartArray("reasons");
            foreach (var r in l.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

/// <summary>
/// Deterministic geodesic between two lokas given a set of resonance links.
/// Algorithm: Dijkstra over -log(strength) with strict tie-break on (hop count, ordinal pair).
/// </summary>
public static class GeodesicGenerator
{
    public const string Ns = "cinema.world.brf.resonance.path";

    public static BrfGeodesicPath FindAndSign(
        LokaAnchorId origin, LokaAnchorId dest,
        IReadOnlyList<BrfResonanceLink> links,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (origin == dest) throw new InvalidOperationException(Reason("origin-equals-dest"));
        if (links is null || links.Count == 0) throw new InvalidOperationException(Reason("no-links"));
        foreach (var l in links)
            if (!BrfResonanceLinkSigner.Verify(l, eExp, n))
                throw new InvalidOperationException(Reason("link-unverified"));

        // Build directed graph from verified links.
        var adj = new Dictionary<LokaAnchorId, List<(LokaAnchorId to, double strength)>>();
        foreach (var l in links)
        {
            if (!adj.TryGetValue(l.SourceAnchor, out var list)) adj[l.SourceAnchor] = list = new();
            list.Add((l.TargetAnchor, l.LinkStrength));
        }
        // Sort neighbours for determinism.
        foreach (var kv in adj) kv.Value.Sort((a, b) => ((int)a.to).CompareTo((int)b.to));

        // Dijkstra over -log(strength).
        var best   = new Dictionary<LokaAnchorId, double>();
        var prev   = new Dictionary<LokaAnchorId, (LokaAnchorId from, double strength)>();
        var queue  = new SortedSet<(double cost, int ord)>(); // (cost, ordinal) — ordinal ensures uniqueness
        var nodeOf = new Dictionary<int, LokaAnchorId>();
        best[origin] = 0.0;
        queue.Add((0.0, (int)origin));
        nodeOf[(int)origin] = origin;

        while (queue.Count > 0)
        {
            var (cost, ord) = queue.Min;
            queue.Remove(queue.Min);
            var node = nodeOf[ord];
            if (node == dest) break;
            if (cost > best[node] + 1e-12) continue;
            if (!adj.TryGetValue(node, out var nbrs)) continue;
            foreach (var (to, s) in nbrs)
            {
                if (s <= 0.0) continue;
                var w = -Math.Log(s);
                var nc = cost + w;
                if (!best.TryGetValue(to, out var existing) || nc + 1e-12 < existing)
                {
                    if (best.ContainsKey(to)) queue.Remove((best[to], (int)to));
                    best[to] = nc;
                    prev[to] = (node, s);
                    queue.Add((nc, (int)to));
                    nodeOf[(int)to] = to;
                }
            }
        }

        if (!best.ContainsKey(dest)) throw new InvalidOperationException(Reason("no-path"));

        // Reconstruct.
        var hopsRev = new List<GeodesicHop>();
        var cur = dest;
        while (cur != origin)
        {
            var (from, s) = prev[cur];
            hopsRev.Add(new GeodesicHop(from, cur, s));
            cur = from;
        }
        hopsRev.Reverse();
        if (hopsRev.Count > BrfGeodesicPath.MaxHops) throw new InvalidOperationException(Reason($"too-many-hops|{hopsRev.Count}"));

        double pathStrength = 1.0;
        foreach (var h in hopsRev) pathStrength *= h.LinkStrength;
        var reasons = new List<string>
        {
            $"{Ns}/hops={hopsRev.Count}",
            $"{Ns}/strength={pathStrength:F6}",
            $"{Ns}/path={string.Join("->", new[] { (int)origin }.Concat(hopsRev.Select(h => (int)h.To)))}",
        };
        var draft = new BrfGeodesicPath(
            Schema:             BrfGeodesicPath.SchemaTag,
            Origin:             origin,
            Destination:        dest,
            Hops:               hopsRev,
            PathStrength:       pathStrength,
            ReasonTrace:        reasons,
            PathHashBlake2bHex: "",
            SignatureHex:       "");
        var bytes = Canonical(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            PathHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BrfGeodesicPath p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != BrfGeodesicPath.SchemaTag) return false;
        if (p.Origin == p.Destination) return false;
        if (p.Hops is null || p.Hops.Count == 0 || p.Hops.Count > BrfGeodesicPath.MaxHops) return false;
        if (p.Hops[0].From != p.Origin) return false;
        if (p.Hops[^1].To  != p.Destination) return false;
        for (int i = 1; i < p.Hops.Count; i++) if (p.Hops[i].From != p.Hops[i - 1].To) return false;
        double prod = 1.0;
        foreach (var h in p.Hops)
        {
            if (h.LinkStrength <= 0.0 || h.LinkStrength > 1.0) return false;
            prod *= h.LinkStrength;
        }
        if (Math.Abs(prod - p.PathStrength) > 1e-9) return false;
        var draft = p with { PathHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PathHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(BrfGeodesicPath p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", p.Schema);
            w.WriteNumber("o", (int)p.Origin);
            w.WriteNumber("d", (int)p.Destination);
            w.WriteStartArray("hops");
            foreach (var h in p.Hops)
            {
                w.WriteStartArray();
                w.WriteNumberValue((int)h.From);
                w.WriteNumberValue((int)h.To);
                w.WriteNumberValue(h.LinkStrength);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteNumber("ps", p.PathStrength);
            w.WriteStartArray("reasons");
            foreach (var r in p.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
