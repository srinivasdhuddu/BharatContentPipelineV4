using SharedLibrary.Models;
using YouTubeService.Models;

namespace YouTubeService.Services;

public interface IYouTubeUploadService
{
    /// <summary>
    /// Upload a video to the appropriate language YouTube channel.
    /// Uses OAuth2 with channel switching via mine=true parameter.
    /// </summary>
    Task<UploadResult> UploadVideoAsync(UploadRequest request, CancellationToken ct = default);

    /// <summary>
    /// Upload all language variants for a pipeline job with staggered scheduling.
    /// Uses time offsets to avoid coordinated pattern detection:
    /// en(T+0), hi(T+2h), te(T+5h), ta(T+8h), kn(T+11h), ml(T+14h), bn(T+17h), mr(T+20h), gu(T+23h), or(T+26h), pa(T+29h).
    /// Adds +/- 30 min random jitter. Sets privacyStatus "private" with publishAt for auto-publish.
    /// </summary>
    /// <param name="job">Pipeline job containing all language variants to upload.</param>
    /// <param name="baseTime">Base time (T+0) from which all offsets are calculated. Defaults to UtcNow.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Staggered upload results for all languages.</returns>
    Task<StaggeredUploadResult> UploadAllLanguagesStaggeredAsync(
        PipelineJob job,
        DateTime? baseTime = null,
        CancellationToken ct = default);
}
