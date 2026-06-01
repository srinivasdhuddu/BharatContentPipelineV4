// Bharat Cinema OS · N10 sub-step N10.4 · RefusalRecord + signer.
//
// "render farm declines and signs the decline." Signed audit-ledger
// entry per §13 of 10_INNOVATIONS_BEYOND_RESEARCH.md.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Antaranga.V1.World;

public sealed record RefusalRecord(
    string Schema,
    string LokaId,
    string SoulId,
    int    AffinityBp,
    string RequestedAction,
    string RefusalReason,
    string RecordHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.antaranga.refusal.v1";
}

public static class RefusalRecordSigner
{
    public const string Ns = "cinema.antaranga.refusal";

    public static RefusalRecord Assemble(
        string lokaId,
        string soulId,
        int    affinityBp,
        string requestedAction,
        string refusalReason)
    {
        if (string.IsNullOrWhiteSpace(lokaId))          throw new InvalidOperationException(Reason("loka-id-empty"));
        if (string.IsNullOrWhiteSpace(soulId))          throw new InvalidOperationException(Reason("soul-id-empty"));
        if (affinityBp < 0 || affinityBp > 10000)       throw new InvalidOperationException(Reason("affinity-out-of-range"));
        if (string.IsNullOrWhiteSpace(requestedAction)) throw new InvalidOperationException(Reason("requested-action-empty"));
        if (string.IsNullOrWhiteSpace(refusalReason))   throw new InvalidOperationException(Reason("refusal-reason-empty"));

        return new RefusalRecord(
            Schema:            RefusalRecord.SchemaTag,
            LokaId:            lokaId,
            SoulId:            soulId,
            AffinityBp:        affinityBp,
            RequestedAction:   requestedAction,
            RefusalReason:     refusalReason,
            RecordHashBlake2b: "",
            SignatureHex:      "");
    }

    private static byte[] CanonicalJson(RefusalRecord r)
    {
        var stripped = r with { RecordHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false, PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static RefusalRecord Sign(RefusalRecord r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RecordHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RefusalRecord r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RecordHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RecordHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
