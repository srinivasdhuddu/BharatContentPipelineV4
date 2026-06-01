// Bharat Cinema OS · Movie V2 composer (full-pillar additive fold — universal).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cmr.V1;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Sml.V2;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Movie.V2;

public static class MovieComposerV2
{
    public const string Ns = "cinema.movie.composition.v2";

    public static MovieCompositionV2 Compose(
        MovieComposition                       v1,
        IReadOnlyList<CmsRigCurveReceipt>      cmsCurves,
        IReadOnlyList<MeiEnvironmentReceipt>   meiEnvironments,
        WorldMemoryLedgerReceipt               cmrLedger,
        IReadOnlyList<ErmRenderReceipt>        ermRenders,
        IReadOnlyList<SmlPoseProjection>       smlProjections,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (v1 is null) throw new InvalidOperationException(Reason("v1-null"));
        if (cmrLedger is null) throw new InvalidOperationException(Reason("cmr-ledger-null"));
        if (cmsCurves       is null || cmsCurves.Count == 0)       throw new InvalidOperationException(Reason("cms-empty"));
        if (meiEnvironments is null || meiEnvironments.Count == 0) throw new InvalidOperationException(Reason("mei-empty"));
        if (ermRenders      is null || ermRenders.Count == 0)      throw new InvalidOperationException(Reason("erm-empty"));
        if (smlProjections  is null || smlProjections.Count == 0)  throw new InvalidOperationException(Reason("sml-empty"));

        if (!MovieComposer.Verify(v1, eExp, n))
            throw new InvalidOperationException(Reason("v1-unverified"));
        if (!WorldMemoryLedgerSigner.Verify(cmrLedger, eExp, n))
            throw new InvalidOperationException(Reason("cmr-unverified"));
        foreach (var c in cmsCurves)
            if (!CmsRigCurveSigner.Verify(c, eExp, n)) throw new InvalidOperationException(Reason($"cms-unverified|{c?.BeatId}"));
        foreach (var m in meiEnvironments)
            if (!MeiEnvironmentSigner.Verify(m, eExp, n)) throw new InvalidOperationException(Reason($"mei-unverified|{m?.BeatId}"));
        foreach (var e in ermRenders)
            if (!ErmRenderSigner.Verify(e, eExp, n)) throw new InvalidOperationException(Reason($"erm-unverified|{e?.BeatId}"));
        foreach (var s in smlProjections)
            if (!SmlPoseProjector.Verify(s, eExp, n)) throw new InvalidOperationException(Reason($"sml-unverified|{s?.ShotId}"));

        var cmsHashes = cmsCurves      .Select(c => c.CurveHashBlake2b      ).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var meiHashes = meiEnvironments.Select(m => m.EnvironmentHashBlake2b).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var ermHashes = ermRenders     .Select(e => e.RenderHashBlake2b     ).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var smlHashes = smlProjections .Select(p => p.ProjectionHashBlake2bHex).OrderBy(s => s, StringComparer.Ordinal).ToList();

        var reasons = new List<string>
        {
            $"{Ns}/movie={v1.MovieId}|v1-hash={v1.CompositionHashBlake2bHex}",
            $"{Ns}/cms={cmsHashes.Count}|mei={meiHashes.Count}|erm={ermHashes.Count}|sml={smlHashes.Count}",
            $"{Ns}/cmr-ledger={cmrLedger.LedgerHashBlake2b}|head={cmrLedger.HeadEntryHash}|entries={cmrLedger.Entries.Count}",
            $"{Ns}/v1-beats={v1.BeatCount}|v1-perf-count={v1.PerformanceBundleHashes.Count}",
            $"{Ns}/pillars-bound=10|additive-pillars=5",
            $"{Ns}/all-substrates-verified=true",
        };

        var draft = new MovieCompositionV2(
            Schema:                       MovieCompositionV2.SchemaTag,
            MovieId:                      v1.MovieId,
            V1CompositionHashHex:         v1.CompositionHashBlake2bHex,
            CmsRigCurveHashes:            cmsHashes,
            MeiEnvironmentHashes:         meiHashes,
            CmrWorldMemoryLedgerHashHex:  cmrLedger.LedgerHashBlake2b,
            ErmRenderHashes:              ermHashes,
            SmlPoseProjectionHashes:      smlHashes,
            ReasonTrace:                  reasons,
            CompositionV2HashBlake2bHex:  "",
            SignatureHex:                 "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            CompositionV2HashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex                = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MovieCompositionV2 c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (c.Schema != MovieCompositionV2.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(c.MovieId)) return false;
        if (c.V1CompositionHashHex?.Length        != MovieCompositionV2.HashHexBytes) return false;
        if (c.CmrWorldMemoryLedgerHashHex?.Length != MovieCompositionV2.HashHexBytes) return false;
        if (c.CompositionV2HashBlake2bHex?.Length != MovieCompositionV2.HashHexBytes) return false;
        if (c.ReasonTrace is null || c.ReasonTrace.Count < MovieCompositionV2.MinReasonTraceCount) return false;
        if (c.CmsRigCurveHashes      is null || c.CmsRigCurveHashes.Count       == 0) return false;
        if (c.MeiEnvironmentHashes   is null || c.MeiEnvironmentHashes.Count    == 0) return false;
        if (c.ErmRenderHashes        is null || c.ErmRenderHashes.Count        == 0) return false;
        if (c.SmlPoseProjectionHashes is null || c.SmlPoseProjectionHashes.Count == 0) return false;
        if (!IsCanonicallySorted(c.CmsRigCurveHashes))       return false;
        if (!IsCanonicallySorted(c.MeiEnvironmentHashes))    return false;
        if (!IsCanonicallySorted(c.ErmRenderHashes))         return false;
        if (!IsCanonicallySorted(c.SmlPoseProjectionHashes)) return false;

        var draft = c with { CompositionV2HashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CompositionV2HashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static bool IsCanonicallySorted(IReadOnlyList<string> xs)
    {
        for (int i = 1; i < xs.Count; i++)
            if (string.CompareOrdinal(xs[i - 1], xs[i]) > 0) return false;
        return true;
    }

    private static byte[] Canonical(MovieCompositionV2 c)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", c.Schema);
            w.WriteString("movie",  c.MovieId);
            w.WriteString("v1",     c.V1CompositionHashHex);
            w.WriteString("cmr",    c.CmrWorldMemoryLedgerHashHex);
            WriteArr(w, "cms", c.CmsRigCurveHashes);
            WriteArr(w, "mei", c.MeiEnvironmentHashes);
            WriteArr(w, "erm", c.ErmRenderHashes);
            WriteArr(w, "sml", c.SmlPoseProjectionHashes);
            WriteArr(w, "reasons", c.ReasonTrace);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static void WriteArr(Utf8JsonWriter w, string key, IReadOnlyList<string> xs)
    {
        w.WriteStartArray(key);
        foreach (var s in xs) w.WriteStringValue(s);
        w.WriteEndArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
