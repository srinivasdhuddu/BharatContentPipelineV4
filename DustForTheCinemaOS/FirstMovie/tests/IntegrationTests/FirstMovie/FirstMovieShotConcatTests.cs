// Cinema OS Phase X · KAN-26 (Story 1) — FirstMovieShotConcat unit tests.
//
// Pure helper tests with a recording IFfmpegRunner stub. We assert:
//   • Concat-demuxer args are emitted when every CutToNext is hard
//     (HardCut / Wipe / MatchCut).
//   • xfade filter graph is emitted when ANY CutToNext is Dissolve / Fade.
//   • Atomic write — the helper writes to {output}.tmp then File.Move's it
//     to the final path; mid-run failures leave no partial final file.
//   • Missing input mp4 → FileNotFoundException.
//   • Empty shot list → ArgumentException.

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.Director;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieShotConcatTests : IDisposable
{
    private readonly string _root;

    public FirstMovieShotConcatTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "kan26_concat_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
        catch { /* best effort */ }
    }

    [Fact]
    public async Task Concat_HardCutChain_UsesConcatDemuxer()
    {
        var shots = MakeShots(3, CutStyle.HardCut);
        var runner = new RecordingFfmpegRunner(_root, "firstmovie.mp4");
        var sut = new FirstMovieShotConcat(runner, NullLogger<FirstMovieShotConcat>.Instance);

        await sut.ConcatAsync(new ShotConcatRequest(shots, Path.Combine(_root, "firstmovie.mp4"), Path.Combine(_root, "concat")), CancellationToken.None);

        runner.LastArgs.Should().NotBeNull();
        runner.LastArgs!.Should().Contain("-f").And.Contain("concat").And.Contain("-safe").And.Contain("-c").And.Contain("copy");
        // Concat-list file exists with one line per shot.
        var listPath = Path.Combine(_root, "concat", "concat-list.txt");
        File.Exists(listPath).Should().BeTrue();
        File.ReadAllLines(listPath).Should().HaveCount(3).And.OnlyContain(l => l.StartsWith("file '"));
        File.Exists(Path.Combine(_root, "firstmovie.mp4")).Should().BeTrue();
    }

    [Fact]
    public async Task Concat_DissolveChain_UsesXfadeFilterGraph()
    {
        var shots = MakeShots(3, CutStyle.Dissolve);
        var runner = new RecordingFfmpegRunner(_root, "firstmovie.mp4");
        var sut = new FirstMovieShotConcat(runner, NullLogger<FirstMovieShotConcat>.Instance);

        await sut.ConcatAsync(new ShotConcatRequest(shots, Path.Combine(_root, "firstmovie.mp4"), Path.Combine(_root, "concat")), CancellationToken.None);

        runner.LastArgs.Should().NotBeNull();
        runner.LastArgs!.Should().Contain("-filter_complex");
        var argsList = runner.LastArgs!.ToList();
        var fg = argsList[argsList.IndexOf("-filter_complex") + 1];
        fg.Should().Contain("xfade=transition=dissolve").And.Contain("acrossfade");
        // Two xfade nodes for 3 shots.
        System.Text.RegularExpressions.Regex.Matches(fg, "xfade=").Count.Should().Be(2);
    }

    [Fact]
    public async Task Concat_FailsCleanly_OnMissingInput()
    {
        var shots = new List<ShotConcatEntry>
        {
            new(Path.Combine(_root, "missing.mp4"), 1.0, CutStyle.HardCut, 0)
        };
        var runner = new RecordingFfmpegRunner(_root, "firstmovie.mp4");
        var sut = new FirstMovieShotConcat(runner, NullLogger<FirstMovieShotConcat>.Instance);

        var act = () => sut.ConcatAsync(new ShotConcatRequest(shots, Path.Combine(_root, "firstmovie.mp4"), Path.Combine(_root, "concat")), CancellationToken.None);
        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task Concat_FailsCleanly_OnEmptyShots()
    {
        var runner = new RecordingFfmpegRunner(_root, "firstmovie.mp4");
        var sut = new FirstMovieShotConcat(runner, NullLogger<FirstMovieShotConcat>.Instance);
        var act = () => sut.ConcatAsync(new ShotConcatRequest(Array.Empty<ShotConcatEntry>(), Path.Combine(_root, "firstmovie.mp4"), Path.Combine(_root, "concat")), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Concat_AtomicWrite_GoesThroughTmpFile()
    {
        var shots = MakeShots(2, CutStyle.HardCut);
        var runner = new RecordingFfmpegRunner(_root, "firstmovie.mp4");
        var sut = new FirstMovieShotConcat(runner, NullLogger<FirstMovieShotConcat>.Instance);

        await sut.ConcatAsync(new ShotConcatRequest(shots, Path.Combine(_root, "firstmovie.mp4"), Path.Combine(_root, "concat")), CancellationToken.None);

        // The runner's last argument was the .tmp target, not the final.
        runner.LastTargetArg.Should().NotBeNull().And.Subject.As<string>().Should().EndWith(".tmp");
        // After the move the .tmp must be gone.
        File.Exists(Path.Combine(_root, "firstmovie.mp4.tmp")).Should().BeFalse();
        File.Exists(Path.Combine(_root, "firstmovie.mp4")).Should().BeTrue();
    }

    private List<ShotConcatEntry> MakeShots(int n, CutStyle cut)
    {
        var list = new List<ShotConcatEntry>();
        for (int i = 0; i < n; i++)
        {
            var p = Path.Combine(_root, $"shot{i}.mp4");
            File.WriteAllBytes(p, new byte[] { 0x00, 0x01, 0x02 });
            // Last shot's CutToNext is meaningless — set HardCut to keep the helper's "tail" rule honest.
            var c = i == n - 1 ? CutStyle.HardCut : cut;
            list.Add(new ShotConcatEntry(p, 2.0, c, i));
        }
        return list;
    }

    /// <summary>Stub IFfmpegRunner that records args + writes a placeholder mp4
    /// at the .tmp path so the helper's File.Move into the final path succeeds.</summary>
    private sealed class RecordingFfmpegRunner : IFfmpegRunner
    {
        private readonly string _root;
        private readonly string _outputName;
        public IReadOnlyList<string>? LastArgs { get; private set; }
        public string? LastTargetArg { get; private set; }

        public RecordingFfmpegRunner(string root, string outputName)
        {
            _root = root;
            _outputName = outputName;
        }

        public Task RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
        {
            LastArgs = arguments;
            LastTargetArg = arguments[^1];
            // Simulate ffmpeg writing the .tmp output.
            File.WriteAllBytes(LastTargetArg!, new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });
            return Task.CompletedTask;
        }
    }
}
