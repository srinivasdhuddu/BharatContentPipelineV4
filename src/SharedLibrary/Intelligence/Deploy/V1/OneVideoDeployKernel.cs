// Bharat Cinema OS - Phase Deploy - OneVideoDeployKernel.
//
// Pure-static. The final signed primitive of the launch
// sequence. Two surfaces:
//
//   1) Deploy(bundle, brotherHandshake, deployedAtUtc, d, e, n)
//      - PRODUCTION entry. Verifies the bundle signature,
//        requires the verbatim brother deploy handshake,
//        calls OneVideoPublicationComposer.RequireDeployReady
//        (which forces real-engine + brother + accepted),
//        pins the locked launch cell, and signs the deploy
//        receipt with environment "production".
//
//   2) DeployCharter(bundle, deployedAtUtc, d, e, n)
//      - CHARTER coverage entry. Used only by the charter
//        test suite. Verifies the bundle signature, pins
//        the locked launch cell, and signs the deploy
//        receipt with environment "charter". Does NOT
//        require real-engine WitnessMode. Production code
//        must NEVER call this.
//
// Vow 8: the two entry points are explicit and signed
// distinctly via the DeployEnvironment field, so a charter
// deploy receipt can never be confused with a production
// deploy receipt.
//
// Reason-trace Ns = "cinema.deploy.onevideo".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.GrandUx.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Deploy.V1;

public sealed class OneVideoDeployFailedException : Exception
{
    public string Stage { get; }
    public OneVideoDeployFailedException(string stage, string reason)
        : base(reason)
    {
        Stage = stage;
    }
}

public static class OneVideoDeployKernel
{
    public const string Ns = "cinema.deploy.onevideo";

    /// <summary>
    /// PRODUCTION entry. Refuses anything but a fully signed
    /// real-engine + brother + accepted bundle accompanied by
    /// the verbatim brother deploy handshake string.
    /// </summary>
    public static OneVideoDeployReceipt Deploy(
        OneVideoPublicationBundle bundle,
        string brotherHandshake,
        DateTime deployedAtUtc,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(brotherHandshake);

        // (1) Bundle signature (cheap pre-check before the
        //     stronger RequireDeployReady gate).
        if (string.IsNullOrEmpty(bundle.BundleHashBlake2b) || string.IsNullOrEmpty(bundle.SignatureHex))
            throw new OneVideoDeployFailedException(
                OneVideoDeployReceipt.StageBundleSignature,
                Reason("bundle-unsigned"));
        if (!OneVideoPublicationComposer.Verify(bundle, eExp, n))
            throw new OneVideoDeployFailedException(
                OneVideoDeployReceipt.StageBundleSignature,
                Reason("bundle-signature-invalid"));

        // (2) Brother's verbatim handshake. Never paraphrase.
        if (!string.Equals(brotherHandshake, OneVideoDeployReceipt.BrotherDeployHandshake, StringComparison.Ordinal))
            throw new OneVideoDeployFailedException(
                OneVideoDeployReceipt.StageBrotherHandshake,
                Reason("brother-handshake-mismatch"));

        // (3) Production-ready (real-engine + brother + accepted).
        OneVideoPublicationComposer.RequireDeployReady(bundle, eExp, n);

        // (4) Locked launch cell pin. N18 Phase U Wave U.2: story
        // axis flows from bundle.StoryAxisTag (already cross-bound
        // by the GrandUx composer across launch+witness+uat).
        AssertAxis(OneVideoDeployReceipt.StageNativityAxis, "bundle-nativity",
            bundle.NativityAxisTag, OneVideoDeployReceipt.DeployNativityAxisTag);
        AssertAxis(OneVideoDeployReceipt.StageFormatAxis, "bundle-format",
            bundle.FormatAxisTag, OneVideoDeployReceipt.DeployFormatAxisTag);

        return BuildAndSign(
            bundle,
            environment: OneVideoDeployReceipt.DeployEnvironmentProduction,
            handshake: brotherHandshake,
            deployedAtUtc,
            d, eExp, n);
    }

    /// <summary>
    /// CHARTER coverage entry. Verifies the bundle signature
    /// + locked cell, then signs the deploy receipt with
    /// environment "charter". Used only by the charter test
    /// suite. Production code must NEVER call this.
    /// </summary>
    public static OneVideoDeployReceipt DeployCharter(
        OneVideoPublicationBundle bundle,
        DateTime deployedAtUtc,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bundle);

        if (string.IsNullOrEmpty(bundle.BundleHashBlake2b) || string.IsNullOrEmpty(bundle.SignatureHex))
            throw new OneVideoDeployFailedException(
                OneVideoDeployReceipt.StageBundleSignature,
                Reason("bundle-unsigned"));
        if (!OneVideoPublicationComposer.Verify(bundle, eExp, n))
            throw new OneVideoDeployFailedException(
                OneVideoDeployReceipt.StageBundleSignature,
                Reason("bundle-signature-invalid"));

        AssertAxis(OneVideoDeployReceipt.StageNativityAxis, "bundle-nativity",
            bundle.NativityAxisTag, OneVideoDeployReceipt.DeployNativityAxisTag);
        AssertAxis(OneVideoDeployReceipt.StageFormatAxis, "bundle-format",
            bundle.FormatAxisTag, OneVideoDeployReceipt.DeployFormatAxisTag);

        return BuildAndSign(
            bundle,
            environment: OneVideoDeployReceipt.DeployEnvironmentCharter,
            handshake: null,
            deployedAtUtc,
            d, eExp, n);
    }

    private static OneVideoDeployReceipt BuildAndSign(
        OneVideoPublicationBundle bundle,
        string environment,
        string? handshake,
        DateTime deployedAtUtc,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (deployedAtUtc.Kind != DateTimeKind.Utc)
            throw new OneVideoDeployFailedException(
                OneVideoDeployReceipt.StageDeployedAt,
                Reason($"deployed-at-not-utc|kind={deployedAtUtc.Kind}"));

        var handshakeHash = handshake is null
            ? OneVideoDeployReceipt.CharterHandshakeSentinelHash
            : Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(handshake), 32).Digest);

        var draft = new OneVideoDeployReceipt(
            Schema: OneVideoDeployReceipt.SchemaTag,
            StoryAxisTag: bundle.StoryAxisTag,
            NativityAxisTag: OneVideoDeployReceipt.DeployNativityAxisTag,
            FormatAxisTag: OneVideoDeployReceipt.DeployFormatAxisTag,
            DeployEnvironment: environment,
            AcceptorId: bundle.AcceptorId,
            Decision: bundle.Decision,
            WitnessMode: bundle.WitnessMode,
            LaunchHashBlake2b: bundle.LaunchHashBlake2b,
            WitnessHashBlake2b: bundle.WitnessHashBlake2b,
            UatHashBlake2b: bundle.UatHashBlake2b,
            BundleHashBlake2b: bundle.BundleHashBlake2b,
            Mp4HashBlake2b: bundle.Mp4HashBlake2b,
            WavHashBlake2b: bundle.WavHashBlake2b,
            BindingHashBlake2b: bundle.BindingHashBlake2b,
            BrotherHandshakeHashBlake2b: handshakeHash,
            DeployedAtUtcIso8601: deployedAtUtc.ToString("O", CultureInfo.InvariantCulture),
            Reason: Reason($"deployed|env={environment}|witnessMode={bundle.WitnessMode}|acceptor={bundle.AcceptorId}|decision={bundle.Decision}"),
            DeployHashBlake2b: "",
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    private static void AssertAxis(string stage, string source, string observed, string expected)
    {
        if (!string.Equals(observed, expected, StringComparison.Ordinal))
            throw new OneVideoDeployFailedException(
                stage,
                Reason($"{source}-{stage}-mismatch|expected={expected}|observed={observed}"));
    }

    private static byte[] CanonicalJson(OneVideoDeployReceipt r)
    {
        var stripped = r with { DeployHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static OneVideoDeployReceipt Sign(
        OneVideoDeployReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            DeployHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OneVideoDeployReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.DeployHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.DeployHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
