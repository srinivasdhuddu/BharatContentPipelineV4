// Bharat Cinema OS - Phase M sub-phase M1 - Film #1 identity assembler + signer.
//
// Pure-static deterministic primitive that materialises the FROZEN
// Film #1 identity (FilmId = "f1-tnarc-2026", Tamil Nadu Arc) per
// BharatCinemaOSAIM/15_FILM_ONE_LOCK.md and TASK_FILM1_WATCHABLE_OUTPUT.md
// and signs it with the charter RSA triple, matching the established
// NES signer pattern (BseScoreMix, EcosystemPatchSpec, ShaderVfxPatchSpec).
//
// Every constant below is the AUTHORITATIVE source-of-truth for Film #1
// downstream of this primitive. Changing any of them invalidates the
// signed identity hash and forces every Phase M downstream receipt to
// be re-signed. That is intentional - this is the Film #1 lock.
//
// Reason-trace Ns = "cinema.filmone.identity".

namespace SharedLibrary.Intelligence.FilmOne.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class FilmIdentityAssembler
{
    public const string Ns = "cinema.filmone.identity";

    // ─── frozen Film #1 identity (verbatim from 15_FILM_ONE_LOCK.md) ──
    public const string FilmId               = "f1-tnarc-2026";
    public const string Title                = "The Man Who Walked Through a Civilization";
    public const string NativityLaneTag      = "Tamil";
    public const string ProtagonistName      = "Ethan Caldwell";
    public const string StoryCategoryTag     = "T6";
    public const string PrimaryFormatTag     = "F2";
    public const string SecondaryFormatTag   = "F18";
    public const string RenderTierTag        = "T720";
    public const int    RenderCostCeilingInr = 7500;
    public const int    TargetRuntimeMinutes = 30;

    // ─── frozen 6 sequence anchors (S1..S6) ───────────────────────────
    public static readonly IReadOnlyList<string> SequenceAnchors = new[]
    {
        "S1 Origin & Arrival",
        "S2 The Walking Begins",
        "S3 The Civilization Speaks",
        "S4 The Awakening",
        "S5 The Reckoning",
        "S6 The Walk That Remains",
    };

    // ─── frozen 5 bound innovations (I1..I5) ──────────────────────────
    public static readonly IReadOnlyList<string> InnovationsBound = new[]
    {
        "I1 Real scene composition (assets + lighting + cinematic camera at 1920x1080)",
        "I2 Rigged animation with phoneme-driven lipsync",
        "I3 Adaptive BGM aligned to ENS-derived beats",
        "I4 World reactivity (wind / fog / light tilt) across S1-S6",
        "I5 Cross-sequence identity preservation (IdentityHash byte-identical S1-S6)",
    };

    public static FilmIdentityReceipt Assemble()
    {
        return new FilmIdentityReceipt(
            Schema:               FilmIdentityReceipt.SchemaTag,
            FilmId:               FilmId,
            Title:                Title,
            NativityLaneTag:      NativityLaneTag,
            ProtagonistName:      ProtagonistName,
            StoryCategoryTag:     StoryCategoryTag,
            PrimaryFormatTag:     PrimaryFormatTag,
            SecondaryFormatTag:   SecondaryFormatTag,
            RenderTierTag:        RenderTierTag,
            RenderCostCeilingInr: RenderCostCeilingInr,
            TargetRuntimeMinutes: TargetRuntimeMinutes,
            SequenceAnchors:      SequenceAnchors,
            InnovationsBound:     InnovationsBound,
            SpecHashBlake2b:      "",
            SignatureHex:         "");
    }

    public static FilmIdentityReceipt Sign(FilmIdentityReceipt receipt, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var bytes = CanonicalJson(receipt);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return receipt with
        {
            SpecHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(FilmIdentityReceipt receipt, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.SpecHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))    return false;
        var bytes = CanonicalJson(receipt);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), receipt.SpecHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static byte[] CanonicalJson(FilmIdentityReceipt receipt)
    {
        var stripped = receipt with { SpecHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }
}
