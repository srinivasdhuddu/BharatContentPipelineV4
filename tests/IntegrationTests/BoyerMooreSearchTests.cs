using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BoyerMooreSearchTests
{
    [Theory]
    [InlineData("abracadabra", "abra", new[] { 0, 7 })]
    [InlineData("aaaaa", "aa", new[] { 0, 1, 2, 3 })]
    [InlineData("abcdef", "xyz", new int[0])]
    [InlineData("hello world", "world", new[] { 6 })]
    [InlineData("a", "a", new[] { 0 })]
    public void Search_FindsAllOccurrences(string text, string pattern, int[] expected)
    {
        var r = BoyerMooreSearch.Search(text, pattern);
        Assert.Equal(expected, r.Matches);
    }

    [Fact]
    public void Search_AgreesWithKmp_OnRandom()
    {
        var rng = new Random(7);
        for (int t = 0; t < 30; t++)
        {
            int n = rng.Next(50, 200);
            int m = rng.Next(1, 6);
            var sb = new System.Text.StringBuilder(n);
            for (int i = 0; i < n; i++) sb.Append((char)('a' + rng.Next(3)));
            var sb2 = new System.Text.StringBuilder(m);
            for (int i = 0; i < m; i++) sb2.Append((char)('a' + rng.Next(3)));
            string text = sb.ToString(), pat = sb2.ToString();
            var bm = BoyerMooreSearch.Search(text, pat);
            var kmp = KmpSearch.Search(text, pat);
            Assert.Equal(kmp.Matches, bm.Matches);
        }
    }

    [Fact]
    public void Search_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => BoyerMooreSearch.Search(null!, "a"));
        Assert.Throws<ArgumentNullException>(() => BoyerMooreSearch.Search("a", null!));
        Assert.Throws<ArgumentException>(() => BoyerMooreSearch.Search("a", ""));
    }
}
