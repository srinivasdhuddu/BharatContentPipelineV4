// Bharat Cinema OS · Tier 2.5 · BseInstrumentBankSigner.
//
// Pure-static signer for the 6-instrument bank. Mints the canonical
// locked manifest (entry list pinned in this file — refusing any
// caller-supplied permutation), hashes catalogue + manifest with
// Blake2b-256, and signs via textbook RSA. Verify recomputes hashes
// and rejects tamper. Ns "cinema.bse.instrument-bank".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Bse.V1.Waveguide;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bse.V1.Bank;

public static class BseInstrumentBankSigner
{
    public const string Ns = "cinema.bse.instrument-bank";

    private static readonly IReadOnlyList<BseInstrumentEntry> LockedEntries = new[]
    {
        new BseInstrumentEntry(
            InstrumentTag:        WaveguideInstrumentTag.Bansuri,
            PhysicsClass:         BseInstrumentEntry.PhysicsWoodwindPipe,
            KernelTypeName:       "SharedLibrary.Intelligence.Bse.V1.Waveguide.WaveguideSynth",
            NativeBridgeRequired: false,
            FundamentalHzMin:     261,
            FundamentalHzMax:     1046,
            IsImplemented:        false),
        new BseInstrumentEntry(
            InstrumentTag:        WaveguideInstrumentTag.Mridangam,
            PhysicsClass:         BseInstrumentEntry.PhysicsBandedBar,
            KernelTypeName:       "SharedLibrary.Intelligence.Bse.V1.BandedWaveguideBarKernel",
            NativeBridgeRequired: true,
            FundamentalHzMin:     80,
            FundamentalHzMax:     600,
            IsImplemented:        true),
        new BseInstrumentEntry(
            InstrumentTag:        WaveguideInstrumentTag.Sitar,
            PhysicsClass:         BseInstrumentEntry.PhysicsPluckedString,
            KernelTypeName:       "SharedLibrary.Intelligence.Bse.V1.KarplusStrongStringKernel",
            NativeBridgeRequired: false,
            FundamentalHzMin:     130,
            FundamentalHzMax:     880,
            IsImplemented:        true),
        new BseInstrumentEntry(
            InstrumentTag:        WaveguideInstrumentTag.Tabla,
            PhysicsClass:         BseInstrumentEntry.PhysicsBandedBar,
            KernelTypeName:       "SharedLibrary.Intelligence.Bse.V1.BandedWaveguideBarKernel",
            NativeBridgeRequired: true,
            FundamentalHzMin:     100,
            FundamentalHzMax:     800,
            IsImplemented:        true),
        new BseInstrumentEntry(
            InstrumentTag:        WaveguideInstrumentTag.Tanpura,
            PhysicsClass:         BseInstrumentEntry.PhysicsDroneString,
            KernelTypeName:       "SharedLibrary.Intelligence.Bse.V1.KarplusStrongStringKernel",
            NativeBridgeRequired: false,
            FundamentalHzMin:     82,
            FundamentalHzMax:     440,
            IsImplemented:        true),
        new BseInstrumentEntry(
            InstrumentTag:        WaveguideInstrumentTag.Veena,
            PhysicsClass:         BseInstrumentEntry.PhysicsPluckedString,
            KernelTypeName:       "SharedLibrary.Intelligence.Bse.V1.KarplusStrongStringKernel",
            NativeBridgeRequired: false,
            FundamentalHzMin:     110,
            FundamentalHzMax:     660,
            IsImplemented:        true),
    };

    public static IReadOnlyList<BseInstrumentEntry> Canonical() => LockedEntries;

    public static BseInstrumentBank MintLocked(BigInteger d, BigInteger eExp, BigInteger n)
    {
        var entries = LockedEntries;
        if (entries.Count != BseInstrumentBank.LockedEntryCount)
            throw new InvalidOperationException(Reason("entry-count-not-locked"));

        for (int i = 1; i < entries.Count; i++)
            if (string.CompareOrdinal(entries[i - 1].InstrumentTag, entries[i].InstrumentTag) >= 0)
                throw new InvalidOperationException(Reason("entries-not-ordinal-sorted"));

        for (int i = 0; i < entries.Count; i++)
            if (!WaveguideInstrumentTag.IsInCatalogue(entries[i].InstrumentTag))
                throw new InvalidOperationException(Reason("entry-tag-outside-catalogue"));

        int implemented = 0, deferred = 0;
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].IsImplemented) implemented++; else deferred++;

        var catalogueBytes = Encoding.UTF8.GetBytes(string.Join("|", JoinTags(entries)));
        var catalogueHash  = Blake2bHash.Hash(catalogueBytes, 32);

        var draft = new BseInstrumentBank(
            Schema:               BseInstrumentBank.SchemaTag,
            Entries:              entries,
            ExpectedEntryCount:   BseInstrumentBank.LockedEntryCount,
            ImplementedCount:     implemented,
            DeferredCount:        deferred,
            CatalogueHashBlake2b: Convert.ToHexString(catalogueHash.Digest),
            ManifestHashBlake2b:  "",
            SignatureHex:         "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);

        return draft with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BseInstrumentBank bank, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bank);
        if (bank.Schema != BseInstrumentBank.SchemaTag) return false;
        if (bank.ExpectedEntryCount != BseInstrumentBank.LockedEntryCount) return false;
        if (bank.Entries.Count != BseInstrumentBank.LockedEntryCount) return false;
        if (string.IsNullOrEmpty(bank.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(bank.SignatureHex)) return false;

        var catalogueBytes = Encoding.UTF8.GetBytes(string.Join("|", JoinTags(bank.Entries)));
        var catalogueHash  = Blake2bHash.Hash(catalogueBytes, 32);
        if (!string.Equals(Convert.ToHexString(catalogueHash.Digest), bank.CatalogueHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJson(bank);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), bank.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + bank.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static IEnumerable<string> JoinTags(IReadOnlyList<BseInstrumentEntry> entries)
    {
        for (int i = 0; i < entries.Count; i++) yield return entries[i].InstrumentTag;
    }

    private static byte[] CanonicalJson(BseInstrumentBank b)
    {
        var stripped = b with { ManifestHashBlake2b = "", SignatureHex = "" };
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
