// Bharat Cinema OS - Epic H2 - NarrativeEnergySimulator.Propose.
// Retires D8 (beats authored, not emergent). Pure-static. Reads
// signed (request, tensor, ledger); when accumulated pressure
// exceeds EmergenceThreshold emits a signed EmergentBeatProposal
// with archetype (Confrontation / Drift / Stillness / Threshold),
// deterministic delta tensor, intensity, and counterfactual reason.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cmr.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Nes.V1;

public static class NarrativeEnergySimulator
{
    public const string Ns = "cinema.nes.beat";

    /// <summary>
    /// Deterministically proposes the next emergent beat from
    /// (request, current ENS tensor, world-memory ledger). Throws
    /// with namespace reason if pressure is below
    /// <see cref="EmergentBeatProposalReceipt.EmergenceThreshold"/>:
    /// emergent beats are inherently sparse, so absence is an
    /// explicit signal.
    /// </summary>
    public static EmergentBeatProposalReceipt Propose(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        WorldMemoryLedgerReceipt ledger)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(ledger);

        if (string.IsNullOrEmpty(request.SignatureHex))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.SignatureHex) || string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(ledger.SignatureHex) || string.IsNullOrEmpty(ledger.LedgerHashBlake2b))
            throw new InvalidOperationException(Reason("ledger-unsigned"));
        if (string.IsNullOrWhiteSpace(tensor.BeatId))
            throw new InvalidOperationException(Reason("tensor-beat-id-empty"));

        var storyTag = request.StoryCategory.ToString();
        var nativityTag = request.NativityLane.ToString();
        if (!string.Equals(ledger.StoryAxisTag, storyTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("story-axis-mismatch"));
        if (!string.Equals(ledger.NativityAxisTag, nativityTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("nativity-axis-mismatch"));

        // Pressure: blend of tensor activity + accumulated ledger weight.
        // Each ENS-energy increment is at most IncrementScale (=0.10);
        // sum-of-three scaled by 3.33 to put pure-tensor pressure in
        // [0,1]. Ledger entries contribute saturating 0.05/entry up to
        // 0.5. Final clamp keeps pressure in [0,1].
        var (dT, dM, dS) = NesEnergySigner.Increments(tensor);
        var tensorPressure = (dT + dM + dS) * 3.33;
        var ledgerPressure = Math.Min(ledger.Entries.Count * 0.05, 0.5);
        var pressure = Clamp01(tensorPressure + ledgerPressure);

        if (pressure < EmergentBeatProposalReceipt.EmergenceThreshold)
        {
            throw new InvalidOperationException(
                Reason($"pressure-below-threshold|pressure={pressure.ToString("F4", CultureInfo.InvariantCulture)}|threshold={EmergentBeatProposalReceipt.EmergenceThreshold.ToString("F4", CultureInfo.InvariantCulture)}"));
        }

        // Archetype scoring (deterministic argmax, enum-order tiebreak).
        var scoreConfrontation = tensor.Tension + tensor.WarPressure + tensor.Fear * 0.5;
        var scoreDrift = tensor.Grief - tensor.Hope + tensor.Fear * 0.25 + 0.5; // shifted positive
        var scoreStillness = tensor.Divinity + tensor.Intimacy;
        var scoreThreshold = tensor.Hope + tensor.Awe;

        var (archetype, runnerUp) = PickArchetype(
            scoreConfrontation, scoreDrift, scoreStillness, scoreThreshold);

        // Delta tensor: deterministic [-0.05, +0.05] perturbation per
        // axis keyed by (Ns, tensorHash, ledgerHash, axisIndex). Same
        // pattern as the convergence kernel; replay-stable.
        var ledgerKey = string.IsNullOrEmpty(ledger.LedgerHashBlake2b)
            ? ledger.HeadEntryHash
            : ledger.LedgerHashBlake2b;
        var deltaTension = HashPerturb(tensor.TensorHashBlake2b, ledgerKey, 0);
        var deltaDivinity = HashPerturb(tensor.TensorHashBlake2b, ledgerKey, 1);
        var deltaGrief = HashPerturb(tensor.TensorHashBlake2b, ledgerKey, 2);
        var deltaHope = HashPerturb(tensor.TensorHashBlake2b, ledgerKey, 3);

        var intensity = pressure;
        var confidence = Clamp01(pressure - EmergentBeatProposalReceipt.EmergenceThreshold);
        var counterfactual = Reason(
            $"archetype={archetype}|pressure={pressure.ToString("F4", CultureInfo.InvariantCulture)}|threshold={EmergentBeatProposalReceipt.EmergenceThreshold.ToString("F4", CultureInfo.InvariantCulture)}|if-runner-up-had-won-archetype-would-be={runnerUp}");

        return new EmergentBeatProposalReceipt(
            Schema: EmergentBeatProposalReceipt.SchemaTag,
            ProposedBeatId: $"{tensor.BeatId}|emergent|{archetype}",
            StoryAxisTag: storyTag,
            NativityAxisTag: nativityTag,
            Archetype: archetype,
            DeltaTension: deltaTension,
            DeltaDivinity: deltaDivinity,
            DeltaGrief: deltaGrief,
            DeltaHope: deltaHope,
            Pressure: pressure,
            Intensity: intensity,
            Confidence: confidence,
            CounterfactualReason: counterfactual,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourceLedgerHashBlake2b: ledgerKey,
            ProposalHashBlake2b: "",
            SignatureHex: "");
    }

    private static (EmergentBeatArchetype winner, EmergentBeatArchetype runnerUp) PickArchetype(
        double sc, double sd, double ss, double st)
    {
        // Enum-order tiebreak: Confrontation=0, Drift=1, Stillness=2, Threshold=3.
        Span<double> scores = stackalloc double[4] { sc, sd, ss, st };
        int winnerIdx = 0;
        for (int i = 1; i < 4; i++)
            if (scores[i] > scores[winnerIdx]) winnerIdx = i;

        int runnerIdx = -1;
        for (int i = 0; i < 4; i++)
        {
            if (i == winnerIdx) continue;
            if (runnerIdx == -1 || scores[i] > scores[runnerIdx]) runnerIdx = i;
        }
        return ((EmergentBeatArchetype)winnerIdx, (EmergentBeatArchetype)runnerIdx);
    }

    private static double HashPerturb(string hash1, string hash2, int axisIdx)
    {
        var key = Encoding.UTF8.GetBytes($"{Ns}|{hash1}|{hash2}|{axisIdx}");
        var digest = Blake2bHash.Hash(key, 32).Digest;
        ulong u = 0;
        for (int i = 0; i < 8; i++) u = (u << 8) | digest[i];
        var unit = (double)u / ulong.MaxValue;        // [0,1]
        var signed = unit * 2.0 - 1.0;                // [-1,1]
        return signed * 0.05;                         // [-0.05,+0.05]
    }

    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

    private static byte[] CanonicalJson(EmergentBeatProposalReceipt r)
    {
        var stripped = r with { ProposalHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static EmergentBeatProposalReceipt Sign(
        EmergentBeatProposalReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ProposalHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EmergentBeatProposalReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ProposalHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ProposalHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
