// Bharat Cinema OS · E23 — Multi-Modal signers.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Modal.V1;

public static class ModalOutputSigner
{
    public const string Ns = "cinema.modal.output";

    public static ModalOutputReceipt Assemble(
        string storySeedHashBlake2b,
        ModalKind modality,
        string modalitySchemaTag,
        string payloadHashBlake2b)
    {
        if (string.IsNullOrEmpty(storySeedHashBlake2b)) throw new InvalidOperationException(Reason("story-seed-hash-empty"));
        if (!Enum.IsDefined(typeof(ModalKind), modality)) throw new InvalidOperationException(Reason("modality-unknown"));
        if (string.IsNullOrWhiteSpace(modalitySchemaTag)) throw new InvalidOperationException(Reason("modality-schema-empty"));
        if (string.IsNullOrEmpty(payloadHashBlake2b)) throw new InvalidOperationException(Reason("payload-hash-empty"));

        var lineageInput = Encoding.UTF8.GetBytes($"{Ns}:{storySeedHashBlake2b}:{modality}:{payloadHashBlake2b}");
        var lineage = Blake2bHash.Hash(lineageInput, 32);

        return new ModalOutputReceipt(
            ModalOutputReceipt.SchemaTag,
            storySeedHashBlake2b,
            modality,
            modalitySchemaTag,
            payloadHashBlake2b,
            Convert.ToHexString(lineage.Digest),
            "",
            "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(ModalOutputReceipt r)
    {
        var stripped = r with { OutputHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static ModalOutputReceipt Sign(ModalOutputReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            OutputHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ModalOutputReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.OutputHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.OutputHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class ModalBundleSigner
{
    public const string Ns = "cinema.modal.bundle";

    public static ModalBundleReceipt Assemble(string storySeedHashBlake2b, ImmutableArray<ModalOutputReceipt> outputs)
    {
        if (string.IsNullOrEmpty(storySeedHashBlake2b)) throw new InvalidOperationException(Reason("story-seed-hash-empty"));
        if (outputs.IsDefault) throw new InvalidOperationException(Reason("outputs-default"));
        if (outputs.IsEmpty) throw new InvalidOperationException(Reason("outputs-empty"));

        var seen = new HashSet<ModalKind>();
        foreach (var o in outputs)
        {
            if (string.IsNullOrEmpty(o.OutputHashBlake2b) || string.IsNullOrEmpty(o.SignatureHex))
                throw new InvalidOperationException(Reason("output-unsigned"));
            if (!string.Equals(o.StorySeedHashBlake2b, storySeedHashBlake2b, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Reason("output-seed-hash-mismatch"));
            if (!seen.Add(o.Modality)) throw new InvalidOperationException(Reason("modality-duplicate"));
        }

        var sb = new StringBuilder();
        sb.Append("cinema.modal.bundle.merkle:").Append(outputs.Length).Append('|');
        for (int i = 0; i < outputs.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(outputs[i].LineageHashBlake2b);
        }
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new ModalBundleReceipt(
            ModalBundleReceipt.SchemaTag,
            storySeedHashBlake2b,
            outputs,
            Convert.ToHexString(merkle.Digest),
            "",
            "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(ModalBundleReceipt r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static ModalBundleReceipt Sign(ModalBundleReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ModalBundleReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.BundleHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
