// Cinema OS A.1 (KAN-15) — Multi-speaker synthesizer.
// Orchestrates the dialogue rendering pipeline:
//   1. Parse the script into [Speaker, Text] segments.
//   2. Resolve each segment to (provider, voiceId) via the per-character map.
//   3. Synthesize each segment in order (sequential — keeps GPU memory bounded).
//   4. Concat with an 80ms crossfade between turns.
//   5. Persist provenance: for each segment, log {speaker, providerId, voiceId, durationSec}.
//
// The contract guarantees segment durations sum to total duration within ±xfade*N/1000s.
// Caller (VoiceController) parses RIFF on the final WAV to enforce Bug #8 voice==video math.

using SharedLibrary.Voice;
using VoiceService.Services.Providers;

namespace VoiceService.Services;

public sealed record SpeakerVoiceMapping(string ProviderId, string VoiceId, string Language);

public sealed record MultiSpeakerSynthesisRequest(
    Guid JobId,
    string Script,
    IReadOnlyDictionary<string, SpeakerVoiceMapping> SpeakerMap,
    SpeakerVoiceMapping DefaultMapping,
    int CrossfadeMs = 80,
    string DefaultSpeaker = "Narrator");

public sealed record SegmentProvenance(
    int Index,
    int LineNumber,
    string Speaker,
    string ProviderId,
    string VoiceId,
    string Language,
    int CharCount,
    double DurationSec);

public sealed record MultiSpeakerSynthesisResult(
    string AudioFilePath,
    string AudioUrl,
    double TotalDurationSec,
    IReadOnlyList<SegmentProvenance> Segments);

public sealed class MultiSpeakerSynthesizer
{
    private readonly IVoiceProviderRegistry _providers;
    private readonly IConfiguration _config;
    private readonly ILogger<MultiSpeakerSynthesizer> _log;

    public MultiSpeakerSynthesizer(
        IVoiceProviderRegistry providers,
        IConfiguration config,
        ILogger<MultiSpeakerSynthesizer> log)
    {
        _providers = providers;
        _config = config;
        _log = log;
    }

    public async Task<MultiSpeakerSynthesisResult> SynthesizeAsync(
        MultiSpeakerSynthesisRequest request, CancellationToken ct)
    {
        var segments = SpeakerScriptParser.Parse(request.Script, request.DefaultSpeaker);
        if (segments.Count == 0)
            throw new InvalidOperationException("Script parsed to zero segments.");

        var clips = new List<byte[]>(segments.Count);
        var provenance = new List<SegmentProvenance>(segments.Count);

        for (int i = 0; i < segments.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var seg = segments[i];
            var mapping = ResolveMapping(seg.Speaker, request);
            var provider = _providers.Get(mapping.ProviderId);

            var rq = new VoiceSynthesisRequest(
                VoiceId: mapping.VoiceId,
                Text: seg.Text,
                Language: mapping.Language);
            var res = await provider.SynthesizeAsync(rq, ct).ConfigureAwait(false);

            clips.Add(res.WavBytes);
            provenance.Add(new SegmentProvenance(
                Index: i,
                LineNumber: seg.LineNumber,
                Speaker: seg.Speaker,
                ProviderId: mapping.ProviderId,
                VoiceId: mapping.VoiceId,
                Language: mapping.Language,
                CharCount: seg.Text.Length,
                DurationSec: res.DurationSeconds));

            _log.LogInformation(
                "Multi-speaker synth: job={Job} seg={Idx}/{Total} speaker={Speaker} provider={Provider} voice={Voice} dur={Dur:F2}s",
                request.JobId, i + 1, segments.Count, seg.Speaker, mapping.ProviderId, mapping.VoiceId, res.DurationSeconds);
        }

        var combined = WavCrossfadeMixer.ConcatWithCrossfade(clips, request.CrossfadeMs);
        var totalDuration = WavInspector.GetDurationSeconds(combined);

        var outputDir = _config["Voice:OutputPath"] ?? Path.Combine(Path.GetTempPath(), "bharat_audio");
        Directory.CreateDirectory(outputDir);
        var fileName = $"{request.JobId}_multispeaker.wav";
        var filePath = Path.Combine(outputDir, fileName);
        await File.WriteAllBytesAsync(filePath, combined, ct).ConfigureAwait(false);

        _log.LogInformation(
            "Multi-speaker synth complete: job={Job} segments={Count} totalDuration={Total:F2}s file={Path}",
            request.JobId, segments.Count, totalDuration, filePath);

        return new MultiSpeakerSynthesisResult(
            AudioFilePath: filePath,
            AudioUrl: $"/api/voice/audio/{fileName}",
            TotalDurationSec: totalDuration,
            Segments: provenance);
    }

    private static SpeakerVoiceMapping ResolveMapping(
        string speaker, MultiSpeakerSynthesisRequest request)
    {
        // Case-insensitive lookup, fall back to default mapping.
        foreach (var kv in request.SpeakerMap)
        {
            if (string.Equals(kv.Key, speaker, StringComparison.OrdinalIgnoreCase))
                return kv.Value;
        }
        return request.DefaultMapping;
    }
}
