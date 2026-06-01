// Bharat Cinema OS \u00b7 N18 Phase U Wave U.6 \u2014 ISceneComposer seam.
//
// The CinematicLiveMovieRunner consumes a Blender-Python (bpy) scene
// script as a string. Pre-U.6 the script was hardcoded inside the
// runner with the T7 pilot stand-in primitives (see
// `Stories/T7KrishnaArjunaSceneComposer.cs`). U.6 extracts the script
// behind this interface so the runner kernel is story-agnostic and
// tenants can register their own composer (substituting
// `CinematicLiveMovieRunner.DefaultSceneComposer`) without forking
// the runner.
//
// Reason-trace Ns: cinema.movie.live.composer

using SharedLibrary.Intelligence.Movie.V1;

namespace SharedLibrary.Intelligence.Movie.V1.Live.Composition;

public interface ISceneComposer
{
    /// <summary>
    /// Emit a self-contained Blender 5.1 Python script that, given
    /// the argv tail `frames_dir total_frames width height samples`,
    /// renders <paramref name="movie"/>.RequiredSeconds worth of PNG
    /// frames into <paramref name="movie"/>'s output frames directory.
    /// MUST be deterministic and ASCII-safe.
    /// </summary>
    string BuildBpyScript(CinematicMovieReceipt movie);

    /// <summary>
    /// A short stable identifier for the composer. The bootstrap pilot
    /// uses its `ComposerId` from the pilot story file (see
    /// `T7KrishnaArjunaSceneComposer.ComposerId`). The id is echoed
    /// into receipt Reason strings to make the substitution-debt
    /// substrate visible in signed audit trails.
    /// </summary>
    string ComposerId { get; }
}
