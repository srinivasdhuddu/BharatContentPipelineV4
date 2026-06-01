// Bharat Cinema OS · N32.1 · Universal PilotStory substrate · in-memory registry.
//
// Default IPilotStoryRegistry implementation backed by an immutable map of
// pre-verified PilotStoryBindingManifest instances. Vow-4 fail-closed: any
// constructor input that fails Verify is REJECTED at construction time —
// the registry never holds an unverified manifest.
//
// Reason-trace Ns = "cinema.pilot-story.registry".

namespace SharedLibrary.Intelligence.PilotStory.V1;

using System;
using System.Collections.Generic;
using System.Numerics;

public sealed class PilotStoryBindingRegistry : IPilotStoryRegistry
{
    public const string Ns = "cinema.pilot-story.registry";

    private readonly Dictionary<string, PilotStoryBindingManifest> _byPilot;

    public PilotStoryBindingRegistry(
        IReadOnlyList<PilotStoryBindingManifest> verifiedManifests,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(verifiedManifests);
        _byPilot = new Dictionary<string, PilotStoryBindingManifest>(StringComparer.Ordinal);
        foreach (var m in verifiedManifests)
        {
            if (m is null)
                throw new InvalidOperationException(Reason("manifest-null"));
            if (!PilotStoryBindingManifestSigner.Verify(m, eExp, n))
                throw new InvalidOperationException(Reason($"manifest-verify-failed|pilot={m.PilotStoryId}"));
            if (!_byPilot.TryAdd(m.PilotStoryId, m))
                throw new InvalidOperationException(Reason($"duplicate-pilot-story-id|pilot={m.PilotStoryId}"));
        }
    }

    public bool TryResolveCharacterId(string pilotStoryId, string roleKey, out string characterId)
    {
        characterId = string.Empty;
        if (string.IsNullOrWhiteSpace(pilotStoryId)) return false;
        if (string.IsNullOrWhiteSpace(roleKey))      return false;
        if (!PilotStoryRoleKeys.IsKnown(roleKey))    return false;
        if (!_byPilot.TryGetValue(pilotStoryId, out var m)) return false;
        foreach (var b in m.Bindings)
        {
            if (string.Equals(b.RoleKey, roleKey, StringComparison.Ordinal))
            {
                characterId = b.CharacterId;
                return true;
            }
        }
        return false;
    }

    public bool TryResolveBlockingHint(string pilotStoryId, string roleKey, out string blockingHint)
    {
        blockingHint = string.Empty;
        if (string.IsNullOrWhiteSpace(pilotStoryId)) return false;
        if (string.IsNullOrWhiteSpace(roleKey))      return false;
        if (!PilotStoryRoleKeys.IsKnown(roleKey))    return false;
        if (!_byPilot.TryGetValue(pilotStoryId, out var m)) return false;
        foreach (var b in m.Bindings)
        {
            if (string.Equals(b.RoleKey, roleKey, StringComparison.Ordinal))
            {
                blockingHint = b.BlockingHint;
                return true;
            }
        }
        return false;
    }

    public int PilotStoryCount => _byPilot.Count;
    public bool ContainsPilotStory(string pilotStoryId)
        => !string.IsNullOrEmpty(pilotStoryId) && _byPilot.ContainsKey(pilotStoryId);

    private static string Reason(string detail) => $"{Ns}|{detail}";
}
