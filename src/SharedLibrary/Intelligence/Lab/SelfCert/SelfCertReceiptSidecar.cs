// Bharat Cinema OS · Stage-1 Development · E0.5.S6 — Sidecar IO.
//
// Canonical sidecar path: `<mp4Path>.selfcert.json`. The sidecar is
// the *only* artefact the operator ever inspects for a verdict
// (Charter §12 / operator-zero contract).
//
// Charter §5 Ns; §7 pure-static; §9 the sidecar bytes are
// canonical-JSON of an already-signed receipt → signer's Verify
// catches any post-write tamper.

using System;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

public static class SelfCertReceiptSidecar
{
    public const string Ns = "cinema.dev.selfcert.sidecar";

    public const string SidecarSuffix = ".selfcert.json";

    public static string SidecarPath(string mp4Path)
    {
        ArgumentNullException.ThrowIfNull(mp4Path);
        return mp4Path + SidecarSuffix;
    }

    /// <summary>
    /// Writes a signed receipt as canonical JSON next to the mp4.
    /// Refuses to overwrite an existing sidecar unless <paramref name="overwrite"/> is true.
    /// </summary>
    public static string Write(SelfCertReceipt signed, string mp4Path, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(signed);
        ArgumentNullException.ThrowIfNull(mp4Path);
        if (string.IsNullOrEmpty(signed.SignatureHex))
            throw new InvalidOperationException(
                $"{Ns}|refuse-unsigned-write|signature-empty");

        var path = SidecarPath(mp4Path);
        if (File.Exists(path) && !overwrite)
            throw new IOException(
                $"{Ns}|sidecar-already-exists|path={path}");

        var bytes = JsonSerializer.SerializeToUtf8Bytes(signed, SerializerOptions);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>
    /// Canonical serializer options — same shape as the signer so
    /// that signed receipts persist as byte-stable JSON across
    /// runs / OSes / cultures.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    /// <summary>Reads a sidecar file alongside the given mp4.</summary>
    public static SelfCertReceipt Read(string mp4Path)
    {
        ArgumentNullException.ThrowIfNull(mp4Path);
        var path = SidecarPath(mp4Path);
        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"{Ns}|sidecar-missing|path={path}", path);
        var bytes = File.ReadAllBytes(path);
        var r = JsonSerializer.Deserialize<SelfCertReceipt>(bytes, SerializerOptions);
        return r ?? throw new InvalidDataException($"{Ns}|sidecar-deserialize-null|path={path}");
    }

    /// <summary>
    /// Full chain verification:
    /// 1. Read sidecar.
    /// 2. Re-compute mp4 SHA-256 and compare to the receipt's
    ///    Mp4Sha256Hex (rejects swapping a valid sidecar onto a
    ///    different mp4).
    /// 3. Run <see cref="SelfCertReceiptSigner.Verify"/> over the
    ///    receipt itself (rejects any byte tamper inside the JSON).
    /// </summary>
    public static bool Verify(string mp4Path, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(mp4Path);
        SelfCertReceipt receipt;
        try { receipt = Read(mp4Path); }
        catch { return false; }

        string mp4Hex;
        try { mp4Hex = Mp4ContentHash.ComputeSha256Hex(mp4Path); }
        catch { return false; }

        if (!string.Equals(mp4Hex, receipt.Mp4Sha256Hex, StringComparison.OrdinalIgnoreCase))
            return false;

        return SelfCertReceiptSigner.Verify(receipt, eExp, n);
    }
}
