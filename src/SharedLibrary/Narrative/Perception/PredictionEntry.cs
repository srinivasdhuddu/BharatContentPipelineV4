using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Perception;

/// <summary>
/// BNOS Phase I §2 — one entry in the <see cref="PredictionLedger"/>.
///
/// <para>
/// A prediction made at a given graph index about the NEXT node's expected
/// phase + emotion-class. Compared after-the-fact against the actual next
/// node to populate the <see cref="SurpriseCurve"/>.
/// </para>
/// <para>Pure value. No clock, no random.</para>
/// </summary>
/// <param name="AtIndex">Index in <see cref="NarrativeGraph.Nodes"/> at which the prediction was made.</param>
/// <param name="ForIndex">Index in <see cref="NarrativeGraph.Nodes"/> the prediction is about (typically <see cref="AtIndex"/> + 1).</param>
/// <param name="ExpectedPhase">Predicted next phase.</param>
/// <param name="ExpectedCharged">True if a charged (non-calm) emotion is expected; false if calm baseline.</param>
public sealed record PredictionEntry(
    int AtIndex,
    int ForIndex,
    NarrativePhase ExpectedPhase,
    bool ExpectedCharged);
