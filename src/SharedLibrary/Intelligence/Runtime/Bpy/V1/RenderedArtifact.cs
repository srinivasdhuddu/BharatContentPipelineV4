// Phase A1 (REAL_CINEMA_OS_LOCK_PLAN) — BlenderRunner artefact types.
//
// Closes the biggest honest gap from the 17-epic baseline: KAN-351 +
// KAN-355 emitted Blender 4.5 Python scripts as view-source text and
// hashed them, but no `bpy` was ever invoked at runtime. This module
// drives `blender --background --python <script>` as a real subprocess
// and records the rendered-frame bytes in a signed artefact.
//
// When the host machine has no Blender on PATH, the runner falls back
// to a deterministic placeholder frame and records that fact honestly
// in `RenderedArtifact.Status`. The signed record never lies about
// what produced the frame (Charter rule #12).
//
// Ns: cinema.rcos.runtime.bpy

namespace SharedLibrary.Intelligence.Runtime.Bpy.V1;

public enum RenderedArtifactStatus
{
    /// <summary>Real Blender 4.5+ executed the script and wrote the frame.</summary>
    RenderedByBlender45,

    /// <summary>Blender not installed on PATH; deterministic placeholder PGM written instead.</summary>
    BlenderNotAvailableDeterministicPlaceholder,
}

/// <summary>
/// Result of attempting to render one frame from a signed Blender script.
/// Carries the bytes-hash of the frame file (PGM or PNG) so downstream
/// signers can prove which pixels they consumed. <see cref="Status"/>
/// distinguishes a real render from the honest placeholder fallback.
/// </summary>
public sealed record RenderedArtifact(
    string Schema,
    string JobId,
    string ScriptHashBlake2b,
    string FrameBytesHashBlake2b,
    int FrameWidth,
    int FrameHeight,
    long FrameByteLength,
    string BlenderVersionLine,        // "Blender 4.5.0" or "blender-not-available"
    RenderedArtifactStatus Status,
    string ProducedAtUtcIso,
    string ArtifactHashBlake2b,       // filled by signer
    string SignatureHex)              // filled by signer
{
    public const string SchemaTag = "cinema.rcos.runtime.bpy.artifact.v1";
}
