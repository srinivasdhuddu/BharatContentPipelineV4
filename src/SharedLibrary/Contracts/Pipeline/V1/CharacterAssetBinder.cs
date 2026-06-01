using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Models;

/// <summary>
/// BNOS Phase I §H-6 — pure helper that binds a job's
/// <see cref="CharacterReference"/> list into a deterministic
/// <see cref="Guid"/> asset-id list ready to feed
/// <c>SubmitCinematicRenderAsync</c>.
///
/// <para>
/// Why this exists: <see cref="CharacterReference.CharacterId"/> is a free-form
/// string ("hero", "villain"), but the cinematic render pipeline expects
/// <c>IReadOnlyList&lt;Guid&gt;? assetIds</c>. Until a dedicated
/// <c>CharacterService</c> persists rows in an asset registry, we derive a
/// deterministic Guid per <c>(jobId, characterId)</c> tuple via SHA1 truncation.
/// The same Guid will be re-derived by any future <c>CharacterService</c>
/// implementation so binding is forward-compatible.
/// </para>
/// <para>
/// Pure / no clock / no random / no IO (§I-2 honoured). Caller passes the
/// already-loaded <c>CharacterReferences</c> list — this helper performs no
/// repository access.
/// </para>
/// </summary>
public static class CharacterAssetBinder
{
    /// <summary>
    /// Builds the deterministic asset-id list for a job's character references.
    ///
    /// <para>
    /// Skips entries whose <see cref="CharacterReference.CharacterId"/> is
    /// null/whitespace OR whose portrait path AND URL are both empty (an
    /// unbound reference cannot map to a renderable asset). Duplicate
    /// character ids dedupe to a single Guid (case-sensitive ordinal).
    /// </para>
    /// <para>
    /// Returns <c>null</c> when <paramref name="references"/> is null/empty
    /// or after filtering yields zero rows — the caller's existing
    /// <c>assetIds: null</c> contract continues to apply unchanged in that case.
    /// </para>
    /// </summary>
    /// <param name="jobId">Pipeline job id (must not be <see cref="Guid.Empty"/>).</param>
    /// <param name="references">Character references to bind. May be null/empty.</param>
    /// <returns>Deterministic asset-id list or <c>null</c> when no bindable refs exist.</returns>
    public static IReadOnlyList<Guid>? Bind(Guid jobId, IReadOnlyList<CharacterReference>? references)
    {
        if (jobId == Guid.Empty)
            throw new ArgumentException("JobId must not be Guid.Empty.", nameof(jobId));
        if (references is null || references.Count == 0)
            return null;

        // HashSet preserves first-seen ordering via parallel List, dedup by characterId.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<Guid>(references.Count);

        foreach (var r in references)
        {
            if (r is null) continue;
            var characterId = r.CharacterId;
            if (string.IsNullOrWhiteSpace(characterId)) continue;

            // An unbound reference (no portrait at all) cannot be rendered.
            var hasPortrait =
                !string.IsNullOrWhiteSpace(r.LocalFilePath)
                || !string.IsNullOrWhiteSpace(r.ReferenceImageUrl);
            if (!hasPortrait) continue;

            if (!seen.Add(characterId)) continue;

            result.Add(DeriveAssetId(jobId, characterId));
        }

        return result.Count == 0 ? null : result;
    }

    /// <summary>
    /// Pure derivation: <c>SHA1(jobId.ToString("D") + '|' + characterId)</c>
    /// truncated to 16 bytes → <see cref="Guid"/>. Stable across runs and
    /// processes. Exposed for tests and for any future <c>CharacterService</c>
    /// that needs to mint matching asset rows.
    /// </summary>
    public static Guid DeriveAssetId(Guid jobId, string characterId)
    {
        if (jobId == Guid.Empty)
            throw new ArgumentException("JobId must not be Guid.Empty.", nameof(jobId));
        if (string.IsNullOrWhiteSpace(characterId))
            throw new ArgumentException("CharacterId must not be null or whitespace.", nameof(characterId));

        Span<byte> hash = stackalloc byte[20]; // SHA1 = 20 bytes
        var input = Encoding.UTF8.GetBytes(jobId.ToString("D") + "|" + characterId);
        SHA1.HashData(input, hash);
        Span<byte> guidBytes = stackalloc byte[16];
        hash[..16].CopyTo(guidBytes);
        return new Guid(guidBytes);
    }
}
