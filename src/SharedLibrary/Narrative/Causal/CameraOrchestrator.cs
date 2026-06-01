using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Causal;

/// <summary>
/// BNOS Commit 16b — deterministic camera focus selector.
///
/// <para>
/// Picks one entity per beat to anchor the camera on. Honours an explicit
/// human-centric focus when set; otherwise falls back to
/// <c>argmax(<see cref="EntityState.InfluenceMagnitude"/>)</c> across the
/// supplied state map. Ties are broken by <see cref="EntityType"/> ascending
/// (Human=0 wins) and then by <c>EntityId</c> Ordinal — both deterministic.
/// </para>
/// <para>
/// <b>Locks</b>: §I-2 deterministic — no clock / no random / no IO.
/// §I-3 inert — emits a focus selection, never authors content.
/// §K rule #5 — under 100 LOC.
/// </para>
/// </summary>
public static class CameraOrchestrator
{
    /// <summary>
    /// Resolve the focus entity for one beat.
    /// </summary>
    /// <param name="entities">Universe of declared entities.</param>
    /// <param name="states">Current dynamic state map (typically the propagator output).</param>
    /// <param name="explicitHumanFocusId">If set, this id is honoured verbatim and the magnitude path is skipped. May be <c>null</c>.</param>
    /// <returns>The chosen focus, or <c>null</c> when no candidate exists.</returns>
    public static CameraFocus? Resolve(
        IReadOnlyDictionary<string, NarrativeEntity> entities,
        IReadOnlyDictionary<string, EntityState> states,
        string? explicitHumanFocusId)
    {
        if (entities is null) throw new ArgumentNullException(nameof(entities));
        if (states is null)   throw new ArgumentNullException(nameof(states));

        if (!string.IsNullOrWhiteSpace(explicitHumanFocusId)
            && entities.TryGetValue(explicitHumanFocusId, out var human)
            && human.Type == EntityType.Human)
        {
            var st = states.TryGetValue(human.Id, out var hs) ? hs : EntityState.From(human);
            return new CameraFocus(human.Id, human.Type, st.InfluenceMagnitude(), CameraFocusReason.ExplicitHuman);
        }

        // argmax InfluenceMagnitude with deterministic tie-break.
        var best = entities.Values
            .Select(e => (entity: e, state: states.TryGetValue(e.Id, out var s) ? s : EntityState.From(e)))
            .OrderByDescending(t => t.state.InfluenceMagnitude())
            .ThenBy(t => (int)t.entity.Type)
            .ThenBy(t => t.entity.Id, StringComparer.Ordinal)
            .FirstOrDefault();

        if (best.entity is null) return null;
        return new CameraFocus(
            best.entity.Id,
            best.entity.Type,
            best.state.InfluenceMagnitude(),
            CameraFocusReason.MaxInfluence);
    }
}

/// <summary>BNOS Commit 16b — locked focus reasons.</summary>
public enum CameraFocusReason
{
    /// <summary>Focus was explicitly set on a human and honoured verbatim.</summary>
    ExplicitHuman = 0,
    /// <summary>Focus picked by argmax(InfluenceMagnitude) with deterministic tie-break.</summary>
    MaxInfluence  = 1,
}

/// <summary>BNOS Commit 16b — output of <see cref="CameraOrchestrator.Resolve"/>.</summary>
public sealed record CameraFocus(
    string EntityId,
    EntityType Type,
    double InfluenceMagnitude,
    CameraFocusReason Reason);
