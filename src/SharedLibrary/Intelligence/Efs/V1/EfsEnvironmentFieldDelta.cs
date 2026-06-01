// Bharat Cinema OS · E36 — Environment Field Source (EFS) strict-Ns alias.
//
// Per TASK_STREAM_12 / EXECUTION_TRACKER deferred item: "Explicit
// `Efs.EnvironmentFieldDelta` (E36 has no dedicated Ns) — additive
// aliasing (Law 15) when brother triggers." Today's Stage-1 layer
// ships `runtime.env.v1.participation` (5 GN params) + `cinema.aft.field`
// (6-axis acoustic field). E36 demanded a unified "EnvironmentFieldDelta"
// envelope under strict Ns `cinema.efs.field`.
//
// This alias signs a thin envelope binding (verified EnvironmentDelta
// hash + optional verified AcousticFieldDelta hash) so downstream
// readers can query an E36-named receipt without breaking the two
// underlying primitives.
//
// Ns: cinema.efs.field
// Pure-static, deterministic, RSA-signed. Fail-closed on either
// inner receipt being unverified.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Aft.V1;
using SharedLibrary.Intelligence.Runtime.Env.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Efs.V1;

public sealed record EfsEnvironmentFieldDelta(
    string Schema,
    string BeatId,
    string EnvironmentDeltaHashBlake2b,
    string EnvironmentDeltaSchema,
    string AcousticFieldDeltaHashBlake2b,    // empty when AFT absent
    string AcousticFieldDeltaSchema,         // empty when AFT absent
    bool HasAcousticField,
    string AliasHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.efs.field.v1";
}

public static class EfsEnvironmentFieldDeltaSigner
{
    public const string Ns = "cinema.efs.field";

    public static EfsEnvironmentFieldDelta Wrap(
        EnvironmentDelta env,
        AcousticFieldDelta? aft,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(env);
        if (!EnvironmentParticipation.Verify(env, eExp, n))
            throw new InvalidOperationException(Reason("env-unverified"));
        if (string.IsNullOrWhiteSpace(env.BeatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));

        string aftHash = "";
        string aftSchema = "";
        bool hasAft = false;
        if (aft is not null)
        {
            if (!AcousticFieldTensorDeriver.Verify(aft, eExp, n))
                throw new InvalidOperationException(Reason("aft-unverified"));
            if (aft.BeatId != env.BeatId)
                throw new InvalidOperationException(Reason("beat-id-mismatch"));
            aftHash = aft.FieldHashBlake2b;
            aftSchema = aft.Schema;
            hasAft = true;
        }

        var draft = new EfsEnvironmentFieldDelta(
            Schema: EfsEnvironmentFieldDelta.SchemaTag,
            BeatId: env.BeatId,
            EnvironmentDeltaHashBlake2b: env.DeltaHashBlake2b,
            EnvironmentDeltaSchema: env.Schema,
            AcousticFieldDeltaHashBlake2b: aftHash,
            AcousticFieldDeltaSchema: aftSchema,
            HasAcousticField: hasAft,
            AliasHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(EfsEnvironmentFieldDelta r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != EfsEnvironmentFieldDelta.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.AliasHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (string.IsNullOrEmpty(r.EnvironmentDeltaHashBlake2b)) return false;
        if (r.EnvironmentDeltaSchema != EnvironmentDelta.SchemaTag) return false;
        if (r.HasAcousticField)
        {
            if (string.IsNullOrEmpty(r.AcousticFieldDeltaHashBlake2b)) return false;
            if (r.AcousticFieldDeltaSchema != AcousticFieldDelta.SchemaTag) return false;
        }
        else
        {
            if (!string.IsNullOrEmpty(r.AcousticFieldDeltaHashBlake2b)) return false;
            if (!string.IsNullOrEmpty(r.AcousticFieldDeltaSchema)) return false;
        }

        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.AliasHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static EfsEnvironmentFieldDelta Sign(EfsEnvironmentFieldDelta r, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            AliasHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(EfsEnvironmentFieldDelta r)
    {
        var stripped = r with { AliasHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("beatId", stripped.BeatId);
            w.WriteString("envHash", stripped.EnvironmentDeltaHashBlake2b);
            w.WriteString("envSchema", stripped.EnvironmentDeltaSchema);
            w.WriteString("aftHash", stripped.AcousticFieldDeltaHashBlake2b);
            w.WriteString("aftSchema", stripped.AcousticFieldDeltaSchema);
            w.WriteBoolean("hasAft", stripped.HasAcousticField);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
