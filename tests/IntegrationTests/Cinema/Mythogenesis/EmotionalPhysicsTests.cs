// Phase F - EmotionalPhysics tests. Sadness bends gravity; hope
// expands diffusion; fear sharpens depth falloff. Roundtrip +
// determinism + tampered-verify gates.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;
using Xunit;

namespace IntegrationTests.Cinema.Mythogenesis;

public class EmotionalPhysicsTests
{
    private static EmotionalPhysicsReceipt Derive(
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5)
    {
        var request = PhaseFFixtures.SignedRequest();
        var tensor = PhaseFFixtures.SignedTensor(
            tension: tension, divinity: divinity, grief: grief, intimacy: intimacy,
            awe: awe, fear: fear, hope: hope, warPressure: warPressure);
        return EmotionalPhysics.Sign(
            EmotionalPhysics.Derive(request, tensor),
            PhaseFFixtures.D, PhaseFFixtures.E, PhaseFFixtures.N);
    }

    [Fact]
    public void Sign_verify_roundtrip_holds()
    {
        var r = Derive();
        EmotionalPhysics.Verify(r, PhaseFFixtures.E, PhaseFFixtures.N).Should().BeTrue();
        r.Schema.Should().Be(EmotionalPhysicsReceipt.SchemaTag);
        r.PhysicsHashBlake2b.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Replay_is_deterministic()
    {
        var a = Derive();
        var b = Derive();
        a.PhysicsHashBlake2b.Should().Be(b.PhysicsHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Sadness_lowers_gravity_and_raises_inertia()
    {
        var calm = Derive(grief: 0.0);
        var sad  = Derive(grief: 1.0);
        sad.GravityScalar.Should().BeLessThan(calm.GravityScalar);
        sad.ParticleInertia.Should().BeGreaterThan(calm.ParticleInertia);
        sad.AcousticCompression.Should().BeGreaterThan(calm.AcousticCompression);
    }

    [Fact]
    public void Hope_expands_atmospheric_diffusion_and_light()
    {
        var bleak = Derive(hope: 0.0);
        var bright = Derive(hope: 1.0);
        bright.AtmosphericDensity.Should().BeGreaterThan(bleak.AtmosphericDensity);
        bright.LightDiffusion.Should().BeGreaterThan(bleak.LightDiffusion);
    }

    [Fact]
    public void Fear_sharpens_depth_falloff()
    {
        var safe  = Derive(fear: 0.0);
        var scared = Derive(fear: 1.0);
        scared.DepthFalloffSharpness.Should().BeGreaterThan(safe.DepthFalloffSharpness);
    }

    [Fact]
    public void Tampered_receipt_breaks_verify()
    {
        var r = Derive();
        var tampered = r with { GravityScalar = r.GravityScalar + 0.01 };
        EmotionalPhysics.Verify(tampered, PhaseFFixtures.E, PhaseFFixtures.N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_tensor_is_refused()
    {
        var request = PhaseFFixtures.SignedRequest();
        var draft = SharedLibrary.Intelligence.Ens.V1.EnsEmotionalTensorSigner.Assemble(
            "beat_unsigned", 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var act = () => EmotionalPhysics.Derive(request, draft);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*tensor-unsigned*");
    }

    [Fact]
    public void All_outputs_are_clamped_zero_to_one()
    {
        var r = Derive(grief: 1.0, hope: 1.0, fear: 1.0, awe: 1.0, divinity: 1.0, tension: 1.0, warPressure: 1.0);
        r.GravityScalar.Should().BeInRange(0.0, 1.0);
        r.ParticleInertia.Should().BeInRange(0.0, 1.0);
        r.AcousticCompression.Should().BeInRange(0.0, 1.0);
        r.AtmosphericDensity.Should().BeInRange(0.0, 1.0);
        r.LightDiffusion.Should().BeInRange(0.0, 1.0);
        r.DepthFalloffSharpness.Should().BeInRange(0.0, 1.0);
    }

    [Fact]
    public void Reason_trace_namespace_is_locked()
    {
        EmotionalPhysics.Ns.Should().Be("cinema.myth.physics");
        EmotionalPhysics.Reason("foo").Should().Be("cinema.myth.physics|foo");
    }
}
