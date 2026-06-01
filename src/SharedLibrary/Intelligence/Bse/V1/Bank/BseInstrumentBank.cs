// Bharat Cinema OS · Tier 2.5 · BseInstrumentBank.
//
// Signed manifest of the 6-instrument bank. Locked entry order
// matches WaveguideInstrumentTag.Catalogue (Bansuri, Mridangam,
// Sitar, Tabla, Tanpura, Veena). CatalogueHash is computed over
// the tag list only; ManifestHash is over the full record minus
// signature; both signed with charter RSA triple.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Bse.V1.Bank;

public sealed record BseInstrumentBank(
    string Schema,
    IReadOnlyList<BseInstrumentEntry> Entries,
    int ExpectedEntryCount,
    int ImplementedCount,
    int DeferredCount,
    string CatalogueHashBlake2b,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bse.instrument-bank.v1";

    public const int LockedEntryCount = 6;
}
