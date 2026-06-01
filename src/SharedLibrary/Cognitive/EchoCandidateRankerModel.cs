using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 7 reference model — pure deterministic
/// "echo" model used to prove the bus replay contract end to end
/// without committing to a specific Phase-8 architecture. Given a
/// list of string candidates, scores each by Blake2b-derived
/// pseudo-utility and returns the ranking. Same (input, seed) always
/// produces the same scores — this is the property the gate verifies.
/// </summary>
public sealed class EchoCandidateRankerModel : ICognitiveModel<EchoCandidateRankerModel.Input, string>
{
    private const string Ns = "VL.cog.cil.echo";

    public sealed record Input(string Topic, IReadOnlyList<string> Candidates);

    public CognitiveModelVersion Version { get; }
    public EchoCandidateRankerModel(string semVer = "1.0.0", long trainedOnSeed = 0L)
    {
        // WeightsHash = Blake2b("echo|<semver>|<trainedOnSeed>") so version
        // pinning behaves as a real model would. Pure, deterministic.
        var token = $"echo|{semVer}|{trainedOnSeed}";
        var h = Blake2bHash.Hash(Encoding.UTF8.GetBytes(token), 16);
        Version = new CognitiveModelVersion("echo-ranker", semVer, Convert.ToHexString(h.Digest), trainedOnSeed);
    }

    public byte[] CanonicalInput(Input input)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };
        // Sort candidates so logically-equal inputs hash equally.
        var stable = new
        {
            topic = input.Topic ?? "",
            candidates = (input.Candidates ?? Array.Empty<string>()).OrderBy(c => c, StringComparer.Ordinal).ToList(),
        };
        return JsonSerializer.SerializeToUtf8Bytes(stable, opts);
    }

    public IReadOnlyList<CognitiveCandidate<string>> Score(Input input, long seed)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (input.Candidates is null || input.Candidates.Count == 0)
            throw new ArgumentException("at least one candidate required.", nameof(input));

        var cands = new List<CognitiveCandidate<string>>(input.Candidates.Count);
        foreach (var c in input.Candidates)
        {
            // Pseudo-score in [0,1] derived from a Blake2b-keyed digest
            // of (seed, topic, candidate). Stable across runs.
            string keyed = $"{Version.WeightsHash}|seed={seed}|t={input.Topic}|c={c}";
            var d = Blake2bHash.Hash(Encoding.UTF8.GetBytes(keyed), 8);
            // Take the first 8 bytes as a non-negative long, then map
            // to [0,1] by dividing by long.MaxValue.
            long raw = 0;
            for (int i = 0; i < 8; i++) raw = (raw << 8) | d.Digest[i];
            raw &= long.MaxValue;
            double score = (double)raw / long.MaxValue;
            cands.Add(new CognitiveCandidate<string>(c,
                Score: score,
                Reasons: new[] { $"{Ns} candidate={c} seed={seed} score={score:F6}" }));
        }
        return cands;
    }
}
