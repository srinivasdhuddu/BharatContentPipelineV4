using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SuffixArrayDc3Tests
{
    [Fact]
    public void Build_Banana_KnownSuffixOrder()
    {
        // suffixes of "banana": indices and strings
        // 0 banana, 1 anana, 2 nana, 3 ana, 4 na, 5 a
        // sorted: a(5), ana(3), anana(1), banana(0), na(4), nana(2)
        var r = SuffixArrayDc3.Build("banana");
        Assert.Equal(new[] { 5, 3, 1, 0, 4, 2 }, r.SuffixArray);
    }

    [Fact]
    public void Build_AgreesWithBruteForce_OnRandom()
    {
        var rng = new Random(11);
        for (int t = 0; t < 20; t++)
        {
            int n = rng.Next(2, 60);
            var sb = new System.Text.StringBuilder(n);
            for (int i = 0; i < n; i++) sb.Append((char)('a' + rng.Next(4)));
            string s = sb.ToString();

            var sa = SuffixArrayDc3.Build(s).SuffixArray;
            var brute = Enumerable.Range(0, n)
                .OrderBy(i => s[i..], StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(brute, sa);
        }
    }

    [Fact]
    public void Build_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => SuffixArrayDc3.Build(null!));
        Assert.Throws<ArgumentException>(() => SuffixArrayDc3.Build(""));
    }
}
