// Bharat Cinema OS · N32 Wave N32.1 — Universal Cinema-OS Pilot-Story Registry substrate.
//
// PURPOSE (brother's standing mandate, verbatim):
//   "no compromise for universal cinema os and no hardcoded".
//
// This file declares the CLOSED set of pilot-agnostic role keys that every
// universal-kernel consumer (VoiceVerseReceipt, CinematicSceneBpyScript,
// downstream renderers/composers) is allowed to reference. The role keys
// themselves are pure structural names — Hero / Antagonist / Environment /
// Narrator — derived from cinematic dramaturgy, NOT from any pilot story.
// They contain ZERO pilot-token strings and are safe to live in the
// universal-kernel namespace.
//
// The concrete IDENTITY behind each role (e.g. who plays "Hero" for the
// T7 cell) is supplied at runtime by a signed PilotStoryBindingManifest
// whose canonical instance lives under a story-namespace exemption path
// (Stories/<story-id>/). Kernel code never sees a pilot literal again.
//
// Reason-trace Ns family: cinema.pilot-story.role-keys

namespace SharedLibrary.Intelligence.PilotStory.V1;

using System;
using System.Collections.Immutable;

public static class PilotStoryRoleKeys
{
    public const string Ns = "cinema.pilot-story.role-keys";

    /// <summary>The dramaturgical protagonist role for a pilot story cell.</summary>
    public const string Hero = "hero";

    /// <summary>The dramaturgical antagonist / counter-pole role for a pilot story cell.</summary>
    public const string Antagonist = "antagonist";

    /// <summary>The environment / setting placeholder role for a pilot story cell.</summary>
    public const string Environment = "environment";

    /// <summary>The off-screen narrator voice role for a pilot story cell.</summary>
    public const string Narrator = "narrator";

    /// <summary>Closed canonical set in ordinal-ascending order. Additions are Law-15 additive.</summary>
    public static readonly ImmutableArray<string> All = ImmutableArray.Create(
        Antagonist, Environment, Hero, Narrator);

    public const int RequiredCount = 4;

    public static bool IsKnown(string roleKey) =>
        !string.IsNullOrEmpty(roleKey) && All.Contains(roleKey, StringComparer.Ordinal);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
