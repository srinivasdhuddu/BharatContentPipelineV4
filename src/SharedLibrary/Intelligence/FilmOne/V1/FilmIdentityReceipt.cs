// Bharat Cinema OS - Phase M (Real Cinematic Output) - sub-phase M1.
//
// Sealed signed identity receipt for Film #1
// (FilmId = "f1-tnarc-2026", "The Man Who Walked Through a Civilization",
//  Tamil Nadu Arc).
//
// Pins (verbatim from BharatCinemaOSAIM/15_FILM_ONE_LOCK.md):
//
//   - FilmId                 ("f1-tnarc-2026")
//   - Title                  ("The Man Who Walked Through a Civilization")
//   - NativityLaneTag        ("Tamil")
//   - ProtagonistName        ("Ethan Caldwell")
//   - StoryCategoryTag       ("T6")  (Historical documentary × T4 long-form)
//   - PrimaryFormatTag       ("F2")  (2.5D parallax foundational)
//   - SecondaryFormatTag     ("F18") (Mythopoetic for select sequences)
//   - RenderTierTag          ("T720")
//   - RenderCostCeilingInr   (7500)
//   - TargetRuntimeMinutes   (30)
//   - SequenceAnchors        [S1..S6] frozen 6-set
//   - InnovationsBound       [I1..I5] frozen 5-set
//   - SpecHashBlake2b        (over canonical receipt minus hash+sig)
//   - SignatureHex           (RSA over SpecHashBlake2b mod n)
//
// The receipt is the deterministic floor for every Phase M sub-phase
// (M2..M12). Every downstream Phase M signer cross-binds back to this
// identity by Blake2b, mirroring the Pae/V1 + BSE patterns.
//
// Schema tag = "cinema.filmone.identity.v1".
// Reason-trace Ns = "cinema.filmone.identity".

namespace SharedLibrary.Intelligence.FilmOne.V1;

using System.Collections.Generic;

public sealed record FilmIdentityReceipt(
    string                  Schema,
    string                  FilmId,
    string                  Title,
    string                  NativityLaneTag,
    string                  ProtagonistName,
    string                  StoryCategoryTag,
    string                  PrimaryFormatTag,
    string                  SecondaryFormatTag,
    string                  RenderTierTag,
    int                     RenderCostCeilingInr,
    int                     TargetRuntimeMinutes,
    IReadOnlyList<string>   SequenceAnchors,
    IReadOnlyList<string>   InnovationsBound,
    string                  SpecHashBlake2b,
    string                  SignatureHex)
{
    public const string SchemaTag = "cinema.filmone.identity.v1";
}
