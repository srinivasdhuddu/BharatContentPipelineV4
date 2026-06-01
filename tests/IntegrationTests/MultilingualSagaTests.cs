using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharedLibrary.Contracts;
using SharedLibrary.Services;
using SharedLibrary.Slideshow;
using Xunit;

namespace IntegrationTests;

public class MultilingualSagaTests
{
    private static readonly SignatureKeys Keys = new(
        D: new BigInteger(2753), E: new BigInteger(17), N: new BigInteger(3233));

    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    private static readonly Dictionary<string, string[]> BeatsByLanguage = new()
    {
        ["hi"] = new[] { "EPF kya hai", "Kaun yogdaan deta hai", "Brokerage aur byaaj", "Nikalne ke niyam", "Tax laabh" },
        ["en"] = new[] { "What is EPF", "Who contributes", "Interest mechanics", "Withdrawal rules", "Tax benefits" },
        ["ta"] = new[] { "EPF enna", "Yaar palikkiraar", "Vaddi vivaram", "Edukkum vidi", "Vari nanmai" },
        ["te"] = new[] { "EPF ante", "Evaru ichhatadu", "Vaddi vivaram", "Telesi tisukune", "Pannu prayojanam" },
        ["kn"] = new[] { "EPF endare", "Yaaru kotuvaru", "Bandi vivara", "Tegedu vidhi", "Tariki labha" },
        ["mr"] = new[] { "EPF kay aahe", "Kon yogadan deto", "Vyaj tapshil", "Kadhnyache niyam", "Karachi sanvad" },
        ["bn"] = new[] { "EPF ki", "Ke daay kore", "Sud bibaran", "Tola niyom", "Korer subidha" },
    };

    private static IReadOnlyList<string> BeatsFor(string lang) => BeatsByLanguage[lang];

    private static JobContract MakeJob(string id, long seed, string primary, params string[] additional) => new(
        JobId: id,
        MasterSeed: seed,
        Mode: JobMode.Slideshow,
        Topic: "How EPF works",
        PrimaryLanguage: primary,
        AdditionalLanguages: additional,
        DurationSeconds: 60,
        KernelVersion: "5.9jn",
        CreatedUtc: FixedUtc);

    [Fact]
    public void Fanout_Produces_OneRecipe_Per_Distinct_Language()
    {
        var job = MakeJob("ml-001", 12345L, "hi", "ta", "en");
        var bundle = MultilingualSaga.Run(job, BeatsFor, new SeedService(job.MasterSeed), FixedUtc, Keys);
        Assert.Equal(3, bundle.PerLanguage.Count);
        Assert.Equal(new[] { "hi", "ta", "en" }, bundle.Languages.ToArray());
        Assert.All(bundle.PerLanguage, l => Assert.NotEmpty(l.ContentHashBlake2b));
    }

    [Fact]
    public void Same_Job_Twice_Produces_ByteEqual_Bundle()
    {
        var jobA = MakeJob("ml-002", 7L, "hi", "ta", "en", "te");
        var jobB = MakeJob("ml-002", 7L, "hi", "ta", "en", "te");
        var b1 = MultilingualSaga.Run(jobA, BeatsFor, new SeedService(jobA.MasterSeed), FixedUtc, Keys);
        var b2 = MultilingualSaga.Run(jobB, BeatsFor, new SeedService(jobB.MasterSeed), FixedUtc, Keys);
        Assert.Equal(b1.BundleHashBlake2b, b2.BundleHashBlake2b);
        Assert.Equal(b1.BundleSignatureHex, b2.BundleSignatureHex);
        for (int i = 0; i < b1.PerLanguage.Count; i++)
        {
            Assert.Equal(b1.PerLanguage[i].ContentHashBlake2b, b2.PerLanguage[i].ContentHashBlake2b);
            Assert.Equal(b1.PerLanguage[i].SignatureHex, b2.PerLanguage[i].SignatureHex);
        }
    }

    [Fact]
    public void Different_Languages_Yield_Different_PerLanguage_Hashes()
    {
        var job = MakeJob("ml-003", 11L, "hi", "ta", "en");
        var b = MultilingualSaga.Run(job, BeatsFor, new SeedService(job.MasterSeed), FixedUtc, Keys);
        var hashes = b.PerLanguage.Select(p => p.ContentHashBlake2b).ToArray();
        Assert.Equal(hashes.Length, hashes.Distinct().Count());
    }

    [Fact]
    public void Bundle_Signature_Verifies()
    {
        var job = MakeJob("ml-004", 99L, "hi", "ta");
        var b = MultilingualSaga.Run(job, BeatsFor, new SeedService(job.MasterSeed), FixedUtc, Keys);
        Assert.True(MultilingualRecipeSigner.Verify(b, Keys.E, Keys.N));
    }

    [Fact]
    public void Tampered_Bundle_Fails_Verification()
    {
        var job = MakeJob("ml-005", 13L, "hi", "en");
        var b = MultilingualSaga.Run(job, BeatsFor, new SeedService(job.MasterSeed), FixedUtc, Keys);
        var tampered = b with { PrimaryLanguage = "ta" };
        Assert.False(MultilingualRecipeSigner.Verify(tampered, Keys.E, Keys.N));
    }

    [Fact]
    public void Unsupported_Language_Throws()
    {
        var job = MakeJob("ml-006", 1L, "hi", "xx");
        Assert.Throws<ArgumentException>(() =>
            MultilingualSaga.Run(job, l => new[] { "x" }, new SeedService(job.MasterSeed), FixedUtc, Keys));
    }

    [Fact]
    public void All_Seven_Indic_Languages_Run_Successfully()
    {
        var job = MakeJob("ml-007", 42L, "hi", "ta", "te", "kn", "mr", "bn", "en");
        var b = MultilingualSaga.Run(job, BeatsFor, new SeedService(job.MasterSeed), FixedUtc, Keys);
        Assert.Equal(7, b.PerLanguage.Count);
        Assert.True(MultilingualRecipeSigner.Verify(b, Keys.E, Keys.N));
        // Each per-language recipe must itself verify via RecipeSigner.
        foreach (var lr in b.PerLanguage)
            Assert.True(RecipeSigner.Verify(lr.Recipe, Keys.E, Keys.N));
    }

    [Fact]
    public void Reasons_Cover_Every_Language_Plus_Summary()
    {
        var job = MakeJob("ml-008", 5L, "hi", "ta", "en");
        var b = MultilingualSaga.Run(job, BeatsFor, new SeedService(job.MasterSeed), FixedUtc, Keys);
        var nss = b.Reasons.Select(r => r.Namespace).ToArray();
        Assert.Contains("VL.cog.multilingual", nss);
        Assert.Contains("VL.cog.multilingual.summary", nss);
        // Three per-language reasons + one summary = 4+.
        Assert.True(b.Reasons.Count >= 4);
    }

    [Fact]
    public void PrimaryLanguage_Duplicated_In_Additional_Is_Deduplicated()
    {
        var job = MakeJob("ml-009", 3L, "hi", "hi", "en", "en");
        var b = MultilingualSaga.Run(job, BeatsFor, new SeedService(job.MasterSeed), FixedUtc, Keys);
        Assert.Equal(2, b.PerLanguage.Count);
        Assert.Equal(new[] { "hi", "en" }, b.Languages.ToArray());
    }
}
