using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class KmpSearchTests
{
    [Theory]
    [InlineData("abracadabra", "abra", new[] { 0, 7 })]
    [InlineData("aaaaa", "aa", new[] { 0, 1, 2, 3 })]
    [InlineData("abcdef", "xyz", new int[0])]
    [InlineData("abcabcabc", "abc", new[] { 0, 3, 6 })]
    [InlineData("a", "a", new[] { 0 })]
    public void Search_FindsAllOccurrences(string text, string pattern, int[] expected)
    {
        var r = KmpSearch.Search(text, pattern);
        Assert.Equal(expected, r.Matches);
    }

    [Fact]
    public void FailureFunction_KnownExample_AbAbAbCa()
    {
        // pattern "ababaca" -> pi = [0,0,1,2,3,0,1]
        var r = KmpSearch.Search("xx", "ababaca");
        Assert.Equal(new[] { 0, 0, 1, 2, 3, 0, 1 }, r.FailureFunction);
    }

    [Fact]
    public void Search_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => KmpSearch.Search(null!, "a"));
        Assert.Throws<ArgumentNullException>(() => KmpSearch.Search("a", null!));
        Assert.Throws<ArgumentException>(() => KmpSearch.Search("a", ""));
    }
}
