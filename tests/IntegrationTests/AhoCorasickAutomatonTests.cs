using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class AhoCorasickAutomatonTests
{
    [Fact]
    public void SearchAll_FindsAllPatternsAndOverlaps()
    {
        var text = "ushers";
        var patterns = new[] { "he", "she", "his", "hers" };
        var r = AhoCorasickAutomaton.SearchAll(text, patterns);

        var got = r.Matches.Select(m => (m.PatternIndex, m.Position)).OrderBy(t => t).ToList();
        var expected = new List<(int, int)>
        {
            (1, 1), // "she" at 1
            (0, 2), // "he"  at 2 (suffix of "she")
            (3, 2), // "hers" at 2
        }.OrderBy(t => t).ToList();
        Assert.Equal(expected, got);
    }

    [Fact]
    public void SearchAll_OverlappingPatterns()
    {
        var text = "ababab";
        var patterns = new[] { "ab", "bab" };
        var r = AhoCorasickAutomaton.SearchAll(text, patterns);
        var got = r.Matches.Select(m => (m.PatternIndex, m.Position)).OrderBy(t => t).ToList();
        var expected = new List<(int, int)>
        {
            (0, 0), (1, 1), (0, 2), (1, 3), (0, 4),
        }.OrderBy(t => t).ToList();
        Assert.Equal(expected, got);
    }

    [Fact]
    public void SearchAll_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => AhoCorasickAutomaton.SearchAll(null!, new[] { "a" }));
        Assert.Throws<ArgumentNullException>(() => AhoCorasickAutomaton.SearchAll("abc", null!));
        Assert.Throws<ArgumentException>(() => AhoCorasickAutomaton.SearchAll("abc", Array.Empty<string>()));
        Assert.Throws<ArgumentException>(() => AhoCorasickAutomaton.SearchAll("abc", new[] { "a", "" }));
    }
}
