// P1.12 — Tests for GpuHostCapability + GpuHostManifestReceipt + lint
// that pins stay frozen in Dockerfile.runtime + docker-compose.yml +
// runbook. Reason-trace Ns: cinema.prelaunch.gpu-host.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Receipts;
using SharedLibrary.RenderEngines;
using Xunit;

namespace IntegrationTests.GpuHost;

[Trait("Phase", "Prelaunch-P1.12-GpuHost")]
public sealed class GpuHostCapabilityTests
{
    public const string Ns = "cinema.prelaunch.gpu-host";

    // Charter triple
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Capability matrix ──────────────────────────

    [Fact(DisplayName = Ns + " | exactly 14 capability axes pinned")]
    public void Has_14_Axes()
    {
        GpuHostCapability.Axes.Length.Should().Be(14);
        GpuHostCapability.CanonicalAxisNames.Length.Should().Be(14);
    }

    [Fact(DisplayName = Ns + " | every locked axis is in the table (no orphans)")]
    public void Locked_Axes_All_Present()
    {
        var expected = new[]
        {
            "BlenderBin", "BlenderImageRef", "BlenderVersion",
            "ColorPipeline", "FfmpegBin",
            "GpuDeviceCount", "GpuDeviceDriver", "GpuModel", "GpuVramGb",
            "HeadlessDisplay", "MinNvidiaDriver",
            "NvidiaDriverCapabilities", "RenderBackend", "RenderEngine",
        };
        var actual = GpuHostCapability.Axes.Select(a => a.Name).OrderBy(n => n, StringComparer.Ordinal);
        actual.Should().Equal(expected.OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact(DisplayName = Ns + " | Blender version pin is 5.1.1 (per brother PRELAUNCH_LOCK_PLAN)")]
    public void Blender_Version_Pin()
    {
        GpuHostCapability.BlenderVersion.Should().Be("5.1.1");
        GpuHostCapability.For("BlenderVersion").Value.Should().Be("5.1.1");
    }

    [Fact(DisplayName = Ns + " | EEVEE-Next + Vulkan + xvfb-run is the locked render path")]
    public void Eevee_Next_Vulkan_XvfbRun()
    {
        GpuHostCapability.RenderEngine.Should().Be("EEVEE-Next");
        GpuHostCapability.RenderBackend.Should().Be("Vulkan");
        GpuHostCapability.HeadlessDisplay.Should().Be("xvfb-run");
    }

    [Fact(DisplayName = Ns + " | NVIDIA driver minimum is 535 (OptiX)")]
    public void Nvidia_Driver_Min()
        => GpuHostCapability.MinNvidiaDriver.Should().Be("535");

    [Fact(DisplayName = Ns + " | NVIDIA_DRIVER_CAPABILITIES pinned to compute,utility (no video)")]
    public void Nvidia_Caps_Pinned()
        => GpuHostCapability.NvidiaDriverCapabilities.Should().Be("compute,utility");

    [Fact(DisplayName = Ns + " | RTX 3070 Laptop / 8 GB VRAM are the locked host pins")]
    public void Host_Pin_3070_8Gb()
    {
        GpuHostCapability.GpuModel.Should().Be("RTX 3070 Laptop");
        GpuHostCapability.GpuVramGb.Should().Be(8);
        GpuHostCapability.GpuDeviceDriver.Should().Be("nvidia");
        GpuHostCapability.GpuDeviceCount.Should().Be(1);
    }

    [Fact(DisplayName = Ns + " | unknown axis throws Ns-prefixed KeyNotFound")]
    public void Unknown_Axis_Throws()
    {
        Action act = () => GpuHostCapability.For("DoesNotExist");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | CanonicalAxisNames is sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = GpuHostCapability.CanonicalAxisNames
                       .OrderBy(n => n, StringComparer.Ordinal).ToArray();
        GpuHostCapability.CanonicalAxisNames.Should().Equal(sorted);
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static GpuHostManifestReceipt DraftReceipt()
        => new(
            Schema:             GpuHostManifestReceipt.SchemaTag,
            AxisCount:          GpuHostCapability.Axes.Length,
            Axes:               GpuHostCapability.Axes
                                  .Select(a => new GpuHostAxisEntry(a.Name, a.Value, a.Source))
                                  .ToArray(),
            PublishedAtUtcIso:  "2026-05-14T00:00:00Z",
            OperatorId:         "ops-charter",
            ContentHashBlake2b: "",
            SignatureHex:       "");

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.gpu-host.manifest.v1)")]
    public void Schema_Pinned()
        => GpuHostManifestReceipt.SchemaTag.Should().Be("cinema.gpu-host.manifest.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.prelaunch.gpu-host)")]
    public void Signer_Ns_Pinned()
        => GpuHostManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = GpuHostManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        GpuHostManifestReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered AxisCount fails verify")]
    public void Tampered_Count_Fails_Verify()
    {
        var signed   = GpuHostManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var tampered = signed with { AxisCount = 99 };
        GpuHostManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | reordered Axes still verifies (Ordinal sort canonical)")]
    public void Reordered_Axes_Verifies()
    {
        var signed    = GpuHostManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var reordered = signed with { Axes = signed.Axes.Reverse().ToArray() };
        var resigned  = GpuHostManifestReceiptSigner.Sign(reordered, D, E, N);
        resigned.ContentHashBlake2b.Should().Be(signed.ContentHashBlake2b);
        resigned.SignatureHex      .Should().Be(signed.SignatureHex);
    }

    [Fact(DisplayName = Ns + " | tampered axis value fails verify")]
    public void Tampered_Value_Fails_Verify()
    {
        var signed   = GpuHostManifestReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var bad      = signed.Axes.Select(a =>
            a.Name == "BlenderVersion" ? a with { Value = "4.5.0" } : a).ToArray();
        var tampered = signed with { Axes = bad };
        GpuHostManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => GpuHostManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails_Verify()
        => GpuHostManifestReceiptSigner.Verify(DraftReceipt(), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => GpuHostManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = GpuHostManifestReceiptSigner.CanonicalJson(DraftReceipt());
        var b = GpuHostManifestReceiptSigner.CanonicalJson(DraftReceipt());
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | BlenderWorker/Dockerfile pins linuxserver/blender + runtime stage")]
    public void Dockerfile_Pin()
    {
        var path = Path.Combine(RepoRoot(), "src", "BlenderWorker", "Dockerfile");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);
        text.Should().Contain("lscr.io/linuxserver/blender:latest",
            Ns + "|blender-image-ref-drift");
        text.Should().Contain("AS runtime", Ns + "|runtime-stage-missing");
        text.Should().Contain("5.1.1", Ns + "|blender-version-pin-drift");
        text.Should().Contain("xvfb-run", Ns + "|headless-display-drift");
        text.Should().Contain("EEVEE-Next", Ns + "|render-engine-drift");
        text.Should().Contain("Vulkan", Ns + "|render-backend-drift");
        text.Should().Contain("driver >= 535", Ns + "|min-nvidia-driver-drift");
    }

    [Fact(DisplayName = Ns + " | docker-compose.yml blenderworker reserves NVIDIA GPU + compute,utility")]
    public void DockerCompose_Pin()
    {
        var path = Path.Combine(RepoRoot(), "docker-compose.yml");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);
        text.Should().Contain("blenderworker:", Ns + "|service-missing");
        text.Should().Contain("driver: nvidia", Ns + "|gpu-driver-drift");
        text.Should().Contain("capabilities: [gpu]", Ns + "|gpu-capabilities-drift");
        text.Should().Contain("NVIDIA_DRIVER_CAPABILITIES=compute,utility",
            Ns + "|nvidia-caps-drift");
        text.Should().Contain("NVIDIA_VISIBLE_DEVICES=all",
            Ns + "|nvidia-visible-drift");
    }

    [Fact(DisplayName = Ns + " | GPU_HOST_RUNBOOK.md exists + documents capability matrix + honest deferrals")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "GPU_HOST_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.gpu-host.manifest.v1");
        text.Should().Contain("EEVEE-Next");
        text.Should().Contain("Vulkan");
        text.Should().Contain("xvfb-run");
        text.Should().Contain("RTX 3070");
        text.Should().Contain("535");
        text.Should().Contain("Honest Deferrals");
        // Every axis name in runbook
        foreach (var name in GpuHostCapability.CanonicalAxisNames)
        {
            text.Should().Contain(name, Ns + "|runbook-missing-axis-" + name);
        }
    }

    [Fact(DisplayName = Ns + " | runbook honestly flags Blender 4.5 vs 5.1.1 docs drift")]
    public void Runbook_Flags_Doc_Drift()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "GPU_HOST_RUNBOOK.md");
        var text = File.ReadAllText(path);
        text.Should().Contain("4.5");
        text.Should().Contain("5.1.1");
        text.Should().Contain("KAN-343");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");
        return dir.FullName;
    }
}
