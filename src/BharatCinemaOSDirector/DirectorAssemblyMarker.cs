// Bharat Cinema OS · Director sibling · skeleton marker.
//
// Pilot-AGNOSTIC universal chassis. The Director project replaces
// what the legacy pilot layer (catalogued in the signed
// manifests/pilot-fence/pilot-fence-v1.json inventory) tried to do
// (per src/CompletedAlready/02_ARCHITECTURAL_VERDICT.md §2) — but
// designed for journey-film case from day one. Films are signed
// FilmIdentity data rows handed to this generic engine; never new
// namespaces or new types.
//
// This file is the empty-skeleton marker. Real director behaviour
// (sequence / Telugu poetry / nativity routing) lands in a later
// phase, separately triggered.
//
// Reason-trace Ns = "cinema.dir.marker".

namespace BharatCinemaOSDirector;

/// <summary>
/// Identity marker for the Director assembly. Enables reflection-based
/// quarantine gates (G-FMQ-5) to locate the assembly without depending
/// on a typed entry point.
/// </summary>
public sealed class DirectorAssemblyMarker
{
    public const string Ns = "cinema.dir.marker";

    /// <summary>Stable identity string echoed in every gate reason trace.</summary>
    public static string AssemblyIdentity => "bharat-cinema-os-director.v0";
}
