using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.State;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS Layer 2 — the reference Narrative VM.
///
/// Executes an <see cref="NarrativeGraph"/> deterministically. Every
/// execution slot produces exactly one <see cref="NarrativeState"/> snapshot
/// in the returned trajectory. The VM never mutates inputs and never produces
/// non-deterministic output.
/// </summary>
public sealed class NarrativeVm : INarrativeVm
{
    private readonly INarrativeScheduler _scheduler;

    public NarrativeVm(INarrativeScheduler? scheduler = null)
    {
        _scheduler = scheduler ?? new TopologicalNarrativeScheduler();
    }

    public NarrativeRunResult Run(NarrativeGraph graph, IReadOnlyList<INarrativeValidator>? validators = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        validators ??= Array.Empty<INarrativeValidator>();

        var schedule = _scheduler.Schedule(graph);

        // Seed character states from every character mentioned in the graph.
        var allCharacters = graph.Nodes
            .SelectMany(n => n.Characters)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        var characters = ImmutableDictionary.CreateBuilder<string, CharacterState>(StringComparer.Ordinal);
        foreach (var id in allCharacters)
            characters[id] = CharacterState.Resting(id);

        var energy = EnergyState.Neutral;
        var trajectory = new List<NarrativeState>(schedule.Count);
        var warnings = new List<string>();

        foreach (var slot in schedule)
        {
            // Apply each node in the slot. Order within a slot is deterministic by id.
            foreach (var nodeId in slot.NodeIds)
            {
                var node = graph.NodeById[nodeId];
                energy = ApplyEnergy(energy, node);
                ApplyCharacters(characters, energy, node);
            }

            energy = energy.Clamped();

            var slotEnd = slot.StartTimeSeconds + slot.DurationSeconds;
            var snapshot = new NarrativeState(
                CurrentTimeSeconds: slotEnd,
                ActiveNodeIds: slot.NodeIds,
                Energy: energy,
                Characters: characters.ToImmutable());

            trajectory.Add(snapshot);

            // Run validators against the just-emitted snapshot.
            foreach (var v in validators)
            {
                var diag = v.Inspect(graph, trajectory, snapshot);
                if (diag is null) continue;

                if (v.HardFail)
                {
                    throw new NarrativeVmException(
                        message: diag,
                        nodeId: slot.NodeIds[0],
                        currentTimeSeconds: snapshot.CurrentTimeSeconds,
                        validatorLabel: v.Label);
                }
                warnings.Add($"[{v.Label}] {diag}");
            }
        }

        return new NarrativeRunResult(
            Trajectory: trajectory.AsReadOnly(),
            Schedule: schedule,
            Warnings: warnings.AsReadOnly());
    }

    private static EnergyState ApplyEnergy(EnergyState e, NarrativeNode node)
    {
        var (dT, dC, dD) = EnergyTransitionRules.DeltaFor(node);
        return new EnergyState(
            Tension: e.Tension + dT,
            Conflict: e.Conflict + dC,
            DialoguePressure: e.DialoguePressure + dD);
    }

    private static void ApplyCharacters(
        ImmutableDictionary<string, CharacterState>.Builder characters,
        EnergyState energy,
        NarrativeNode node)
    {
        // Stress accumulates with global tension; emotion flips when stress crosses the threshold.
        // The 0.10 coefficient is the canonical value from "Cinematic OS Development.docx" §5.5.
        const double stressCoefficient = 0.10;
        const double energyCoefficient = 0.05;

        foreach (var characterId in node.Characters)
        {
            if (!characters.TryGetValue(characterId, out var c))
            {
                c = CharacterState.Resting(characterId);
            }

            var newStress = Math.Clamp(c.Stress + energy.Tension * stressCoefficient, 0.0, 1.0);
            var newEnergy = Math.Clamp(c.Energy + energy.Conflict * energyCoefficient, 0.0, 1.0);
            var newEmotion = newStress > CharacterState.DesperationThreshold
                ? "desperation"
                : node.Emotion;

            characters[characterId] = c with
            {
                Stress = newStress,
                Energy = newEnergy,
                Emotion = newEmotion,
            };
        }
    }
}
