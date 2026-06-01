// Bharat Cinema OS · N32.1 · Universal PilotStory substrate · manifest signer.
//
// Pure-static deterministic signer mirroring PilotFenceManifestSigner +
// CharacterRegistrySigner. Canonical-JSON (hash + signature stripped) ->
// Blake2b-256 -> textbook RSA sign / verify (charter triple {D=2753, E=17,
// N=3233} for fixtures).
//
// Pilot-AGNOSTIC: this file knows NOTHING about T7 / krishna / arjuna /          // FORBIDDEN-LITERAL-ALLOWED: substrate-self header text naming the seven forbidden tokens for prose clarity.
// kurukshetra / mahabharata / bhagavad / rama / sita. It only knows how to     // FORBIDDEN-LITERAL-ALLOWED: substrate-self header text continuation.
// validate a manifest's structural invariants and seal it.
//
// Invariants (validated before sign + on every verify):
//   * PilotStoryId non-empty.
//   * BindingCount > 0 and matches Bindings.Count.
//   * Each Binding: Schema == PilotStoryRoleBinding.SchemaTag, non-empty
//     RoleKey/CharacterId/BlockingHint/EntryHashBlake2b, RoleKey must be a
//     PilotStoryRoleKeys.IsKnown member.
//   * Bindings sorted strictly ascending Ordinal by RoleKey, no duplicates.
//
// Reason-trace Ns = "cinema.pilot-story.binding-manifest".

namespace SharedLibrary.Intelligence.PilotStory.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class PilotStoryBindingManifestSigner
{
    public const string Ns = "cinema.pilot-story.binding-manifest";

    public static string Reason(string detail) => $"{Ns}|{detail}";

    public static PilotStoryRoleBinding SignBinding(PilotStoryRoleBinding b)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (!string.Equals(b.Schema, PilotStoryRoleBinding.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("binding-schema-mismatch"));
        if (string.IsNullOrWhiteSpace(b.RoleKey))      throw new InvalidOperationException(Reason("binding-role-key-empty"));
        if (!PilotStoryRoleKeys.IsKnown(b.RoleKey))    throw new InvalidOperationException(Reason("binding-role-key-unknown"));
        if (string.IsNullOrWhiteSpace(b.CharacterId))  throw new InvalidOperationException(Reason("binding-character-id-empty"));
        if (string.IsNullOrWhiteSpace(b.BlockingHint)) throw new InvalidOperationException(Reason("binding-blocking-hint-empty"));

        var canon = $"{b.Schema}|{b.RoleKey}|{b.CharacterId}|{b.BlockingHint}";
        var hash  = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(canon), 32);
        return b with { EntryHashBlake2b = Convert.ToHexString(hash.Digest) };
    }

    public static PilotStoryBindingManifest Sign(PilotStoryBindingManifest m, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        ValidateInvariants(m);
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return m with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PilotStoryBindingManifest m, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (string.IsNullOrEmpty(m.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex))        return false;
        try { ValidateInvariants(m); } catch { return false; }
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static void ValidateInvariants(PilotStoryBindingManifest m)
    {
        if (m is null)                                                  throw new InvalidOperationException(Reason("manifest-null"));
        if (!string.Equals(m.Schema, PilotStoryBindingManifest.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("manifest-schema-mismatch"));
        if (string.IsNullOrWhiteSpace(m.PilotStoryId))                  throw new InvalidOperationException(Reason("pilot-story-id-empty"));
        if (m.Bindings is null)                                         throw new InvalidOperationException(Reason("bindings-null"));
        if (m.Bindings.Count == 0)                                      throw new InvalidOperationException(Reason("bindings-empty"));
        if (m.BindingCount != m.Bindings.Count)                         throw new InvalidOperationException(Reason("binding-count-mismatch"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? prev = null;
        foreach (var b in m.Bindings)
        {
            if (b is null)                                              throw new InvalidOperationException(Reason("binding-null"));
            if (!string.Equals(b.Schema, PilotStoryRoleBinding.SchemaTag, StringComparison.Ordinal))
                                                                        throw new InvalidOperationException(Reason("binding-schema-mismatch"));
            if (string.IsNullOrWhiteSpace(b.RoleKey))                   throw new InvalidOperationException(Reason("binding-role-key-empty"));
            if (!PilotStoryRoleKeys.IsKnown(b.RoleKey))                 throw new InvalidOperationException(Reason("binding-role-key-unknown"));
            if (string.IsNullOrWhiteSpace(b.CharacterId))               throw new InvalidOperationException(Reason("binding-character-id-empty"));
            if (string.IsNullOrWhiteSpace(b.BlockingHint))              throw new InvalidOperationException(Reason("binding-blocking-hint-empty"));
            if (string.IsNullOrWhiteSpace(b.EntryHashBlake2b))          throw new InvalidOperationException(Reason("binding-entry-hash-empty"));
            if (!seen.Add(b.RoleKey))                                   throw new InvalidOperationException(Reason("duplicate-role-key"));
            if (prev is not null && StringComparer.Ordinal.Compare(prev, b.RoleKey) >= 0)
                                                                        throw new InvalidOperationException(Reason("unsorted-role-keys"));
            prev = b.RoleKey;
        }
    }

    public static byte[] CanonicalJson(PilotStoryBindingManifest m)
    {
        var stripped = m with
        {
            ManifestHashBlake2b = string.Empty,
            SignatureHex        = string.Empty,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, JsonOpts());
        return ms.ToArray();
    }

    private static JsonSerializerOptions JsonOpts() => new()
    {
        WriteIndented        = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy  = null,
    };
}
