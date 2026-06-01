namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS §H — multilingual compilation surface.
///
/// <para>
/// Per master-doc §H, the same <see cref="Conducting.ConductionRequest"/> is compiled into
/// N languages by:
/// </para>
/// <list type="number">
///   <item>Translating only the <c>DialogueTurn.Text</c> field (graph structure, emotion,
///         character state, beats are untouched — language-invariant).</item>
///   <item>Re-running phoneme alignment per language (using the language's locked
///         phoneme set from <see cref="LanguageProfile.Phonemes"/>).</item>
///   <item>Re-stamping the conduction request's <c>AlignmentsByTurnId</c> with the per-language
///         alignments so the conductor's conversation scheduler picks up the new
///         phoneme-true durations.</item>
/// </list>
/// <para>
/// Pure / deterministic for fixed translator output. Zero I/O at this layer; the network-
/// backed translator is injected from the orchestrator.
/// </para>
/// </summary>
public interface IMultilingualCompiler
{
    /// <summary>Compile <paramref name="request"/> into <paramref name="targetLanguageCode"/>.</summary>
    /// <param name="request">Source-language conduction request.</param>
    /// <param name="sourceLanguageCode">BCP-47 code of the source language (e.g. <c>"en-IN"</c>).</param>
    /// <param name="targetLanguageCode">BCP-47 code of the target language. May equal source.</param>
    LocalisedConductionRequest Localise(
        Conducting.ConductionRequest request,
        string sourceLanguageCode,
        string targetLanguageCode);
}
