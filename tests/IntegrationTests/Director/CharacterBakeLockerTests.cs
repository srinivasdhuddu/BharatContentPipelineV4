// BCOS-D9 — CharacterBakeLocker + CharacterBakeRouter facts.
//
// Locks:
//   1. Lock is deterministic — same request → byte-equal lock.
//   2. Lock with the charter fixture verifies with the fixture.
//   3. Any tampered field (faceSeed, lora, rig, time, characterId) → Verify=false.
//   4. Empty/whitespace ContentHashHex or SignatureHex → Verify=false.
//   5. Router resolves all locks present + signed → Ok=true.
//   6. Router missing-lock → loud refusal "missing-lock:<id>:<shot>".
//   7. Router signature-tamper → loud refusal "signature-tamper:<id>:<shot>".
//   8. Router empty character id → loud refusal "empty-character-id:<shot>".
//   9. CanonicalBytes are stable across runs.
//  10. Null args throw.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class CharacterBakeLockerTests
{
    private const string Ns = "VL.cog.dir.asset.character";
    private static readonly DateTimeOffset T = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static CharacterBakeLockRequest Req(
        string id = "ethan-caldwell",
        long seed = 4242,
        string lora = "lora-sha256-abc",
        string rig = "rig-sha256-def",
        DateTimeOffset? when = null) =>
        new(id, seed, lora, rig, when ?? T);

    [Fact]
    public void Lock_Is_Deterministic_For_Same_Request()
    {
        var a = CharacterBakeLocker.LockWithFixture(Req());
        var b = CharacterBakeLocker.LockWithFixture(Req());
        a.Should().Be(b);
        a.ContentHashHex.Length.Should().Be(64);
        a.ContentHashHex.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void Lock_With_Fixture_Verifies_With_Fixture()
    {
        var l = CharacterBakeLocker.LockWithFixture(Req());
        CharacterBakeLocker.VerifyWithFixture(l).Should().BeTrue();
    }

    [Theory]
    [InlineData("characterId")]
    [InlineData("faceSeed")]
    [InlineData("lora")]
    [InlineData("rig")]
    [InlineData("time")]
    public void Tampered_Field_Fails_Verify(string which)
    {
        var l = CharacterBakeLocker.LockWithFixture(Req());
        var tampered = which switch
        {
            "characterId" => l with { CharacterId = "imposter" },
            "faceSeed"    => l with { FaceSeed = 9999 },
            "lora"        => l with { LoraWeightsHash = "lora-tampered" },
            "rig"         => l with { RigBlendHash = "rig-tampered" },
            "time"        => l with { LockedAtUtc = T.AddSeconds(1) },
            _ => throw new ArgumentException("which")
        };
        CharacterBakeLocker.VerifyWithFixture(tampered).Should().BeFalse();
    }

    [Fact]
    public void Empty_Hash_Or_Signature_Fails_Verify()
    {
        var l = CharacterBakeLocker.LockWithFixture(Req());
        CharacterBakeLocker.VerifyWithFixture(l with { ContentHashHex = "" }).Should().BeFalse();
        CharacterBakeLocker.VerifyWithFixture(l with { SignatureHex = "" }).Should().BeFalse();
    }

    [Fact]
    public void CanonicalBytes_Are_Stable_Across_Runs()
    {
        var a = CharacterBakeLocker.CanonicalBytes("ethan-caldwell", 4242,
            "lora-sha256-abc", "rig-sha256-def", T);
        var b = CharacterBakeLocker.CanonicalBytes("ethan-caldwell", 4242,
            "lora-sha256-abc", "rig-sha256-def", T);
        a.Should().Equal(b);
    }

    [Fact]
    public void Router_Resolves_All_Locks_When_Present()
    {
        var ethan = CharacterBakeLocker.LockWithFixture(Req(id: "ethan-caldwell"));
        var krish = CharacterBakeLocker.LockWithFixture(Req(id: "krishna", seed: 7));
        var store = new InMemoryCharacterBakeStore(new[] { ethan, krish });

        var outcome = CharacterBakeRouter.Route(
            new[] { "ethan-caldwell", "krishna" }, store, shotId: "S1-b3");

        outcome.Ok.Should().BeTrue();
        outcome.Refusal.Should().BeNull();
        outcome.Entries.Should().HaveCount(2);
        outcome.Entries.All(e => e.Resolved).Should().BeTrue();
        outcome.Entries[0].Reason.Should().StartWith($"{Ns}|resolved:ethan-caldwell:");
        outcome.Entries[0].Reason.Should().EndWith(":S1-b3");
    }

    [Fact]
    public void Router_Missing_Lock_Refuses_Loudly()
    {
        var store = new InMemoryCharacterBakeStore();
        var outcome = CharacterBakeRouter.Route(
            new[] { "arjuna" }, store, shotId: "S2-b7");
        outcome.Ok.Should().BeFalse();
        outcome.Refusal.Should().Be($"{Ns}|refuse:missing-lock:arjuna:S2-b7");
        outcome.Entries.Should().HaveCount(1);
        outcome.Entries[0].Resolved.Should().BeFalse();
        outcome.Entries[0].Lock.Should().BeNull();
    }

    [Fact]
    public void Router_Tampered_Lock_Refuses_Loudly()
    {
        var legit    = CharacterBakeLocker.LockWithFixture(Req(id: "krishna"));
        var tampered = legit with { FaceSeed = 99 };
        var store = new InMemoryCharacterBakeStore(new[] { tampered });
        var outcome = CharacterBakeRouter.Route(
            new[] { "krishna" }, store, shotId: "S3-b1");
        outcome.Ok.Should().BeFalse();
        outcome.Refusal.Should().Be($"{Ns}|refuse:signature-tamper:krishna:S3-b1");
    }

    [Fact]
    public void Router_Empty_Character_Id_Refuses_Loudly()
    {
        var store = new InMemoryCharacterBakeStore();
        var outcome = CharacterBakeRouter.Route(
            new[] { " " }, store, shotId: "S4-b2");
        outcome.Ok.Should().BeFalse();
        outcome.Refusal.Should().Be($"{Ns}|refuse:empty-character-id:S4-b2");
    }

    [Fact]
    public void Router_Partial_Failure_Reports_First_Refusal_But_Records_All_Entries()
    {
        var ethan = CharacterBakeLocker.LockWithFixture(Req(id: "ethan-caldwell"));
        var store = new InMemoryCharacterBakeStore(new[] { ethan });
        var outcome = CharacterBakeRouter.Route(
            new[] { "ethan-caldwell", "arjuna" }, store, shotId: "S5-b9");
        outcome.Ok.Should().BeFalse();
        outcome.Entries.Should().HaveCount(2);
        outcome.Entries[0].Resolved.Should().BeTrue();
        outcome.Entries[1].Resolved.Should().BeFalse();
        outcome.Refusal.Should().Be($"{Ns}|refuse:missing-lock:arjuna:S5-b9");
    }

    [Fact]
    public void Null_Args_Throw()
    {
        ((Action)(() => CharacterBakeLocker.Lock(null!,
            CharacterBakeLocker.FixtureD, CharacterBakeLocker.FixtureN)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => CharacterBakeLocker.Verify(null!,
            CharacterBakeLocker.FixtureE, CharacterBakeLocker.FixtureN)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => CharacterBakeRouter.Route(null!,
            new InMemoryCharacterBakeStore(), "s"))).Should().Throw<ArgumentNullException>();
        ((Action)(() => CharacterBakeRouter.Route(
            Array.Empty<string>(), null!, "s"))).Should().Throw<ArgumentNullException>();
    }
}
