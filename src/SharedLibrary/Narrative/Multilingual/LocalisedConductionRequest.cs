using System.Collections.Generic;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Conducting;

namespace SharedLibrary.Narrative.Multilingual;

/// <summary>
/// BNOS §H — output of <see cref="IMultilingualCompiler.Localise"/>.
///
/// <para>
/// Bundles a localised <see cref="ConductionRequest"/> with the language profile it was
/// compiled against, plus the freshly-generated phoneme stream per turn. Downstream
/// callers (NarrativeService chokepoint, sibling-job creator) treat each
/// <see cref="LocalisedConductionRequest"/> as the unit of "render in this tongue".
/// </para>
/// </summary>
/// <param name="Request">Localised conduction request — translated dialogue + per-language alignments.</param>
/// <param name="Language">The <see cref="LanguageProfile"/> the request was compiled against.</param>
/// <param name="PhonemesByTurnId">Raw phoneme streams produced for each translated turn,
///   keyed by <c>DialogueTurn.Id</c>. Empty when the source request had no
///   <see cref="ConductionRequest.ConversationGraph"/>.</param>
public sealed record LocalisedConductionRequest(
    ConductionRequest Request,
    LanguageProfile Language,
    IReadOnlyDictionary<string, IReadOnlyList<Phoneme>> PhonemesByTurnId);
