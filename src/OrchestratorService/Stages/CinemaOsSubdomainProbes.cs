using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CinemaOS.Ccg;
using CinemaOS.Cpf;
using CinemaOS.Cvs;
using CinemaOS.Eci;
using CinemaOS.Field;
using CinemaOS.Music;
using CinemaOS.Pcr;
using CinemaOS.Reflect;
using CinemaOS.Symbol;
using CinemaOS.World;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Stages;

/// <summary>
/// RCOS-INFRA-2 — Concrete probes for the 10 CinemaOS subdomains.
/// Each probe invokes the simplest deterministic entrypoint of its
/// subdomain primitive. Probes that produce a type with a charter-grade
/// <c>Blake2bHex</c> helper use it directly (<c>ProbeMode = "primitive-canonical"</c>);
/// the rest hash a deterministic UTF-8 string fingerprint of the
/// primitive output (<c>ProbeMode = "output-fingerprint"</c>).
///
/// <para>
/// <see cref="DeterministicProbeBootUtc"/> is the canonical timestamp
/// every probe seeds its primitive's <c>Empty(...)</c> state at, so
/// probe fingerprints are reproducible across deployments. This is
/// production canon, NOT a test fixture (P1.4 audit 2026-05-13).
/// </para>
/// </summary>
internal static class CinemaOsSubdomainProbes
{
    /// <summary>Deterministic boot timestamp shared by every subdomain
    /// probe to seed its primitive's empty-state. Production canon
    /// (not a test fixture); see class-level remarks.</summary>
    public static readonly DateTimeOffset DeterministicProbeBootUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Blake2b-256 hex over a UTF-8 string fingerprint.</summary>
    public static string FingerprintHex(string fingerprint)
    {
        var bytes = Encoding.UTF8.GetBytes(fingerprint);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }
}

/// <summary>Probe for Pillar CCG (Cinematic Gravity) — invokes <see cref="GravityTensorBuilder.Build"/> on a zero-initialised input.</summary>
public sealed class CcgSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Ccg";
    public string Ns => "cinema.ccg.gravity";
    public int Order => 0;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var field = EmotionalFieldSolver.Empty(CinemaOsSubdomainProbes.DeterministicProbeBootUtc, cellCount: 1, decay: 0.5, propagation: 0.25);
        var gravity = MemoryGravityMap.Empty();
        var input = new GravityTensorInput(
            Timestamp: CinemaOsSubdomainProbes.DeterministicProbeBootUtc,
            Field: field,
            SymbolTags: ImmutableArray<SymbolTag>.Empty,
            GravityBindings: ImmutableArray<(string TargetPath, string CellId)>.Empty,
            Gravity: gravity,
            WeightEmotional: 0.25,
            WeightSymbolic: 0.25,
            WeightSpatial: 0.25,
            WeightMemory: 0.25);
        var tensor = GravityTensorBuilder.Build(input);
        var hex = GravityTensorBuilder.Blake2bHex(tensor);
        var reason = $"{Ns}.probe.cells={tensor.Cells.Length}.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "primitive-canonical"));
    }
}

/// <summary>Probe for Pillar CPF (Character Pressure) — invokes <see cref="CharacterPressureSolver.Empty"/>.</summary>
public sealed class CpfSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Cpf";
    public string Ns => "cinema.cpf.pressure";
    public int Order => 1;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var pressure = CharacterPressureSolver.Empty(CinemaOsSubdomainProbes.DeterministicProbeBootUtc);
        var hex = CharacterPressureSolver.Blake2bHex(pressure);
        var reason = $"{Ns}.probe.empty.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "primitive-canonical"));
    }
}

/// <summary>Probe for Pillar CVS (Cinematic VFX Substrate) — invokes <see cref="CvsResolver.Resolve"/> at Calm/0.5.</summary>
public sealed class CvsSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Cvs";
    public string Ns => "cinema.cvs.vfx";
    public int Order => 2;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var activations = CvsResolver.Resolve(EmotionAxis.Calm, 0.5f);
        var sb = new StringBuilder();
        sb.Append(Ns).Append("|count=").Append(activations.Length);
        foreach (var a in activations)
        {
            sb.Append('|').Append(a.Category).Append(':').Append(a.PrimitiveName).Append('@')
              .Append(a.Intensity.ToString("F4", CultureInfo.InvariantCulture));
        }
        var hex = CinemaOsSubdomainProbes.FingerprintHex(sb.ToString());
        var reason = $"{Ns}.probe.axis=Calm.intensity=0.5.count={activations.Length}.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "output-fingerprint"));
    }
}

/// <summary>Probe for Pillar ECI (Environmental Cinematic Influence) — invokes <see cref="EnvironmentReactionResolver.Resolve"/>.</summary>
public sealed class EciSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Eci";
    public string Ns => "cinema.eci.environment";
    public int Order => 3;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var reaction = EnvironmentReactionResolver.Resolve(EmotionAxis.Calm, 0.5f);
        var fp = string.Format(CultureInfo.InvariantCulture,
            "{0}|wind={1:F4}|sky=({2:F4},{3:F4},{4:F4})|particles={5:F4}|shake={6:F4}|dust={7:F4}",
            Ns, reaction.WindStrength, reaction.SkyTint.R, reaction.SkyTint.G, reaction.SkyTint.B,
            reaction.ParticleRateMultiplier, reaction.CameraShakeAmplitude, reaction.DustDensityScale);
        var hex = CinemaOsSubdomainProbes.FingerprintHex(fp);
        var reason = $"{Ns}.probe.axis=Calm.intensity=0.5.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "output-fingerprint"));
    }
}

/// <summary>Probe for Pillar Field (Emotional Field) — invokes <see cref="EmotionalFieldSolver.Empty"/>.</summary>
public sealed class FieldSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Field";
    public string Ns => "cinema.field.emotion";
    public int Order => 4;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var field = EmotionalFieldSolver.Empty(CinemaOsSubdomainProbes.DeterministicProbeBootUtc, cellCount: 4, decay: 0.5, propagation: 0.25);
        var hex = EmotionalFieldSolver.Blake2bHex(field);
        var reason = $"{Ns}.probe.cells={field.Cells.Length}.decay={field.Decay:F4}.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "primitive-canonical"));
    }
}

/// <summary>Probe for Pillar Music — invokes <see cref="MotifLibrary.Default"/>.</summary>
public sealed class MusicSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Music";
    public string Ns => "cinema.music.motif";
    public int Order => 5;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var palette = MotifLibrary.Default();
        var hex = MotifLibrary.Blake2bHex(palette);
        var reason = $"{Ns}.probe.palette={palette.PaletteId}.motifs={palette.Motifs.Length}.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "primitive-canonical"));
    }
}

/// <summary>Probe for Pillar PCR (Persistent Cinematic Reality) — invokes <see cref="WorldStateLedger.Blake2bHex"/> on the empty ledger.</summary>
public sealed class PcrSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Pcr";
    public string Ns => "cinema.pcr.ledger";
    public int Order => 6;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var ledger = ImmutableArray<WorldStateTransition>.Empty;
        var hex = WorldStateLedger.Blake2bHex(ledger);
        var reason = $"{Ns}.probe.empty.transitions=0.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "primitive-canonical"));
    }
}

/// <summary>Probe for Pillar Reflect (Audience Twin) — invokes <see cref="AudienceTwin.Project"/>.</summary>
public sealed class ReflectSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Reflect";
    public string Ns => "cinema.reflect.twin";
    public int Order => 7;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var field = EmotionalFieldSolver.Empty(CinemaOsSubdomainProbes.DeterministicProbeBootUtc, cellCount: 4, decay: 0.5, propagation: 0.25);
        var projection = AudienceTwin.Project(field);
        var fp = string.Format(CultureInfo.InvariantCulture,
            "{0}|val={1:F6}|aro={2:F6}|res={3:F6}",
            Ns, projection.Valence, projection.Arousal, projection.PredictedResonance);
        var hex = CinemaOsSubdomainProbes.FingerprintHex(fp);
        var reason = $"{Ns}.probe.empty-field.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "output-fingerprint"));
    }
}

/// <summary>Probe for Pillar Symbol — invokes <see cref="SymbolLexicon.Blake2bHex"/> on the empty tag list.</summary>
public sealed class SymbolSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "Symbol";
    public string Ns => "cinema.symbol.lexicon";
    public int Order => 8;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var tags = ImmutableArray<SymbolTag>.Empty;
        var hex = SymbolLexicon.Blake2bHex(tags);
        var seedDigest = SymbolLexicon.SeedDigestHex();
        var reason = $"{Ns}.probe.empty.tags=0.seed={seed}.lexicon-digest={seedDigest[..Math.Min(16, seedDigest.Length)]}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "primitive-canonical"));
    }
}

/// <summary>Probe for Pillar World (Memory Gravity Map) — invokes <see cref="MemoryGravityMap.Empty"/>.</summary>
public sealed class WorldSubdomainProbe : ICinemaOsSubdomainProbe
{
    public string Axis => "World";
    public string Ns => "cinema.world.gravity";
    public int Order => 9;

    public Task<CinemaOsSubdomainProbeResult> ProbeAsync(string jobId, long seed, string kernelTraceId, CancellationToken ct)
    {
        var gravity = MemoryGravityMap.Empty();
        var hex = MemoryGravityMap.Blake2bHex(gravity);
        var reason = $"{Ns}.probe.empty.nodes={gravity.Nodes.Length}.seed={seed}.trace={kernelTraceId}";
        return Task.FromResult(new CinemaOsSubdomainProbeResult(hex, reason, "primitive-canonical"));
    }
}
