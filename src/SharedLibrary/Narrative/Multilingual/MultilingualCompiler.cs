using System;
using System.Collections.Generic;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Conversation;

namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS §H — default <see cref="IMultilingualCompiler"/>.
///
/// <para><b>Algorithm:</b></para>
/// <list type="number">
///   <item>Resolve the target <see cref="LanguageProfile"/>. Throws on unknown code.</item>
///   <item>If <see cref="ConductionRequest.ConversationGraph"/> is null → return a localised
///         request that re-uses the source graph and an empty phoneme map (silent plans
///         are language-invariant once dialogue is gone).</item>
///   <item>Otherwise, translate every <see cref="DialogueTurn.Text"/> via the injected
///         <see cref="ITranslator"/> and rebuild the <see cref="ConversationGraph"/> via
///         <see cref="ConversationGraph.Create"/> — this re-runs every Layer-7 invariant
///         (id uniqueness / acyclicity / offset bounds) on the localised graph.</item>
///   <item>Generate per-language phonemes via <see cref="DeterministicPhonemeGenerator.Generate"/>
///         (passing the target language code so future Brahmic-aware generators can
///         specialise without breaking this contract).</item>
///   <item>Re-align via <see cref="PhonemeAligner.Align"/>; stamp the <see cref="ConductionRequest.AlignmentsByTurnId"/>
///         with the per-language map.</item>
/// </list>
/// <para>
/// Pure / deterministic for fixed translator output. Zero I/O.
/// </para>
/// </summary>
public sealed class MultilingualCompiler : IMultilingualCompiler
{
    private readonly ILanguageProfileRegistry _languages;
    private readonly ITranslator _translator;
    private readonly IDeterministicPhonemeGenerator _generator;
    private readonly IPhonemeAligner _aligner;

    public MultilingualCompiler(
        ILanguageProfileRegistry languages,
        ITranslator translator,
        IDeterministicPhonemeGenerator generator,
        IPhonemeAligner aligner)
    {
        _languages = languages ?? throw new ArgumentNullException(nameof(languages));
        _translator = translator ?? throw new ArgumentNullException(nameof(translator));
        _generator = generator ?? throw new ArgumentNullException(nameof(generator));
        _aligner = aligner ?? throw new ArgumentNullException(nameof(aligner));
    }

    /// <summary>All-defaults factory — embedded language registry, identity translator,
    /// and singleton phoneme generator/aligner. Use for tests or source-language passes.</summary>
    public static MultilingualCompiler WithDefaults() =>
        new(LanguageProfileRegistry.WithEmbeddedDefaults(),
            IdentityTranslator.Instance,
            DeterministicPhonemeGenerator.Instance,
            PhonemeAligner.Instance);

    /// <inheritdoc />
    public LocalisedConductionRequest Localise(
        ConductionRequest request,
        string sourceLanguageCode,
        string targetLanguageCode)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(sourceLanguageCode))
            throw new ArgumentException("Source language code must be non-empty.", nameof(sourceLanguageCode));
        if (string.IsNullOrWhiteSpace(targetLanguageCode))
            throw new ArgumentException("Target language code must be non-empty.", nameof(targetLanguageCode));

        var profile = _languages.Get(targetLanguageCode);

        // Silent plan — graph structure is language-invariant; just tag the language.
        if (request.ConversationGraph is null)
        {
            return new LocalisedConductionRequest(
                Request: request,
                Language: profile,
                PhonemesByTurnId: EmptyPhonemes);
        }

        var translatedTurns = new List<DialogueTurn>(request.ConversationGraph.Turns.Count);
        var phonemesByTurn = new Dictionary<string, IReadOnlyList<Phoneme>>(StringComparer.Ordinal);
        var alignmentsByTurn = new Dictionary<string, AlignedTurn>(StringComparer.Ordinal);

        foreach (var t in request.ConversationGraph.Turns)
        {
            var localised = _translator.Translate(t.Text, sourceLanguageCode, targetLanguageCode);
            var newTurn = t with { Text = localised };

            // Use the ORIGINAL turn duration as the phoneme target; alignment will then
            // expand it to the language-true wall-clock duration. This matches the §H rule
            // "audio drives timing": visual durations adjust to phoneme reality, not vice versa.
            var phs = _generator.Generate(localised, t.DurationSeconds, targetLanguageCode);
            phonemesByTurn[t.Id] = phs;
            alignmentsByTurn[t.Id] = _aligner.Align(newTurn, phs);

            translatedTurns.Add(newTurn);
        }

        var alignedTurns = _aligner.ApplyAlignmentsToTurns(translatedTurns, alignmentsByTurn);
        var rebuiltGraph = ConversationGraph.Create(alignedTurns, request.ConversationGraph.Edges);

        var localisedRequest = request with
        {
            ConversationGraph = rebuiltGraph,
            AlignmentsByTurnId = alignmentsByTurn
        };

        return new LocalisedConductionRequest(
            Request: localisedRequest,
            Language: profile,
            PhonemesByTurnId: phonemesByTurn);
    }

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<Phoneme>> EmptyPhonemes =
        new Dictionary<string, IReadOnlyList<Phoneme>>(StringComparer.Ordinal);
}
