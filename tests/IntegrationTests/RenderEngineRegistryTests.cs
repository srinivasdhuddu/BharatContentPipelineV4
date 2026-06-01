using System.Reflection;
using CinematicRenderService.Engines;
using Microsoft.Extensions.Logging;
using SharedLibrary.Enums;
using SharedLibrary.RenderEngines;
using SharedLibrary.RenderEngines.Blender;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// RM.7 — guards the locked count of <see cref="IRenderEngine"/>
/// implementations + the existence of every RM.1–RM.4 artefact.  Adding a
/// fifth engine without updating <see cref="ScopedAssemblies"/> + the planner
/// (RM.5) will fail this test.
/// </summary>
public sealed class RenderEngineRegistryTests
{
    /// <summary>Assemblies that own primary engines.  FallbackRenderEngine (decorator) lives in SharedLibrary; primary engines live in CinematicRenderService.</summary>
    private static readonly Assembly[] ScopedAssemblies =
    {
        typeof(SlideshowEngine).Assembly,           // CinematicRenderService
    };

    public static IEnumerable<object[]> RequiredArtefacts => new[]
    {
        // RM.0 deliverables (already coded as part of STAGE.4)
        new object[] { "src/SharedLibrary/RenderEngines/IRenderEngine.cs" },
        // RM.3/RM.4 contract dependencies
        new object[] { "src/SharedLibrary/RenderEngines/Blender/IBlenderJobService.cs" },
        new object[] { "src/SharedLibrary/Ml/RenderDirector.cs" },
        // RM.1–RM.4 engines
        new object[] { "src/CinematicRenderService/Engines/SlideshowEngine.cs" },
        new object[] { "src/CinematicRenderService/Engines/Parallax2_5DEngine.cs" },
        new object[] { "src/CinematicRenderService/Engines/BlenderParametricEngine.cs" },
        new object[] { "src/CinematicRenderService/Engines/BlenderAutoDirectedEngine.cs" },
    };

    [Theory]
    [MemberData(nameof(RequiredArtefacts))]
    public void Required_Rm_Artefact_Exists(string relativePath)
    {
        var full = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"RM artefact missing: {relativePath}");
    }

    [Fact]
    public void IRenderEngine_HasFourPrimaryImplementations()
    {
        var primary = ScopedAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(IRenderEngine).IsAssignableFrom(t)
                     && !t.IsAbstract
                     && !t.IsInterface)
            .ToList();

        // KAN-7 added RealParallax2_5DEngine as a co-resident of
        // Parallax2_5DEngine for the same RenderMode (selected by config flag
        // "Parallax2_5D:Engine" — "real" vs "ffmpeg"). Locked count is now 5
        // implementations across 4 modes. Engines_Cover_All_Four_RenderModes
        // still asserts the mode count is 4.
        Assert.Equal(5, primary.Count);
    }

    [Fact]
    public void Engines_Cover_All_Four_RenderModes()
    {
        var engineTypes = ScopedAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(IRenderEngine).IsAssignableFrom(t)
                     && !t.IsAbstract
                     && !t.IsInterface)
            .ToList();

        var modes = engineTypes
            .Select(t => InstantiateForMode(t))
            .ToHashSet();

        Assert.Contains(RenderMode.Slideshow, modes);
        Assert.Contains(RenderMode.Parallax2_5D, modes);
        Assert.Contains(RenderMode.BlenderParametric, modes);
        Assert.Contains(RenderMode.BlenderAutoDirected, modes);
        Assert.Equal(4, modes.Count);
    }

    [Fact]
    public void Engines_Have_Stable_Engine_Ids()
    {
        var ids = ScopedAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(IRenderEngine).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface)
            .Select(t => GetEngineIdViaInstance(t))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("slideshow-v1", ids);
        Assert.Contains("cinematic-2_5d-v1", ids);
        Assert.Contains("blender-parametric-v1", ids);
        Assert.Contains("blender-auto-directed-v1", ids);
    }

    [Fact]
    public void NotWiredBlenderJobService_Throws_With_Pointer_To_BL_Milestone()
    {
        var svc = new NotWiredBlenderJobService();
        var spec = new BlenderJobSpec(
            JobId: Guid.NewGuid(),
            SceneNumber: 1,
            Mode: RenderMode.BlenderParametric,
            Archetype: BlenderArchetypes.Devotee,
            Environment: BlenderEnvironments.Studio,
            CameraPreset: BlenderCameraPresets.OrbitWide,
            RenderIrPath: "x",
            OutputMp4Path: "y",
            ProceduralIntensity: 0.5f,
            CostCeilingUsd: 5m);
        var ex = Assert.ThrowsAsync<NotSupportedException>(
            async () => await svc.SubmitAsync(spec, default)).Result;
        Assert.Contains("BL.x", ex.Message);
    }

    // P-CLEAN S9: `HeuristicRenderDirector_Locks_Krishna_To_DivineWarrior`
    // removed alongside the explicit Krishna/Arjuna → DivineWarrior branch
    // in `HeuristicRenderDirector.Direct`. N18 Phase U `CharacterRegistry`
    // will return `RigArchetypeId` per character; the lock-test will return
    // as a data-driven assertion against the signed registry.

    private static RenderMode InstantiateForMode(Type t)
    {
        // Read the Mode property without invoking the (DI-dependent) ctor by
        // grabbing the auto-property's backing constant — engines all hard-code
        // their Mode, so we can read a fresh instance via NoArg/Stub if needed.
        // Easier path: read the Mode getter via a stub-built instance.
        return GetEngineModeViaInstance(t);
    }

    private static RenderMode GetEngineModeViaInstance(Type t)
    {
        var instance = TryBuildEngine(t);
        if (instance is IRenderEngine e) return e.Mode;
        throw new InvalidOperationException($"Could not instantiate {t.FullName} for Mode read.");
    }

    private static string GetEngineIdViaInstance(Type t)
    {
        var instance = TryBuildEngine(t);
        if (instance is IRenderEngine e) return e.EngineId;
        throw new InvalidOperationException($"Could not instantiate {t.FullName} for EngineId read.");
    }

    private static object? TryBuildEngine(Type t)
    {
        // Engines depend on ICinematicRenderer / IBlenderJobService / IRenderDirector / ILogger<>.
        // Use a tiny ad-hoc DI: NullLogger + NotWired blender + a NoOp renderer/director.
        var ctor = t.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
        var args = ctor.GetParameters().Select(p => ResolveStub(p.ParameterType)).ToArray();
        return Activator.CreateInstance(t, args);
    }

    private static object ResolveStub(Type t)
    {
        if (t == typeof(IBlenderJobService)) return new NotWiredBlenderJobService();
        if (t == typeof(SharedLibrary.Ml.IRenderDirector)) return new SharedLibrary.Ml.HeuristicRenderDirector();
        if (t == typeof(CinematicRenderService.Services.ICinematicRenderer)) return new NoOpRenderer();
        // KAN-7 RealParallax2_5DEngine takes IHttpClientFactory + IOptions<Parallax2_5DOptions>.
        if (t == typeof(System.Net.Http.IHttpClientFactory)) return new StubHttpClientFactory();
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Microsoft.Extensions.Options.IOptions<>))
        {
            var inner = t.GetGenericArguments()[0];
            var optionsType = typeof(Microsoft.Extensions.Options.Options);
            var createMi = optionsType.GetMethods()
                .First(m => m.Name == "Create" && m.IsGenericMethodDefinition)
                .MakeGenericMethod(inner);
            return createMi.Invoke(null, new[] { Activator.CreateInstance(inner) })!;
        }
        // ILogger<T> — return a NullLogger<T> via reflection.
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(ILogger<>))
        {
            var nullLoggerType = typeof(Microsoft.Extensions.Logging.Abstractions.NullLogger<>)
                .MakeGenericType(t.GetGenericArguments());
            return nullLoggerType.GetField("Instance", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        }
        throw new InvalidOperationException($"Lint stub: unhandled dependency type {t.FullName}");
    }

    private sealed class StubHttpClientFactory : System.Net.Http.IHttpClientFactory
    {
        public System.Net.Http.HttpClient CreateClient(string name) => new();
    }

    private sealed class NoOpRenderer : CinematicRenderService.Services.ICinematicRenderer
    {
        public CinematicRenderService.Services.RenderDispatchResult Enqueue(
            CinematicRenderService.Services.RenderRequest req) => throw new NotImplementedException();
        public Task<CinematicRenderService.Services.RenderJob> RunAsync(
            CinematicRenderService.Services.RenderRequest req, CancellationToken ct)
            => throw new NotImplementedException();
        public CinematicRenderService.Services.FfmpegPlan Plan(
            CinematicRenderService.Services.RenderRequest req) => throw new NotImplementedException();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
