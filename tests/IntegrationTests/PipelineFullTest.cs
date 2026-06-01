using System.Net.Http.Json;
using System.Text.Json;
using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace IntegrationTests;

/// <summary>
/// Full pipeline integration test for the Bharat Content Pipeline.
/// Tests the complete workflow from script generation to video rendering.
/// </summary>
public class PipelineFullTest : IAsyncLifetime
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly JsonSerializerOptions _jsonOptions;

    // Expected languages for 11 channel videos
    private static readonly string[] ExpectedLanguages =
    [
        "en", "hi", "ta", "te", "kn", "ml", "mr", "bn", "gu", "pa", "or"
    ];

    public PipelineFullTest()
    {
        _baseUrl = Environment.GetEnvironmentVariable("PIPELINE_BASE_URL") ?? "http://localhost:5000";
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(_baseUrl),
            Timeout = TimeSpan.FromMinutes(30) // Long timeout for full pipeline
        };
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _httpClient.Dispose();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Full pipeline test: Bhagavad Gita topic
    /// 1. Start pipeline for Bhagavad Gita
    /// 2. Poll through ALL stages (Draft → Published)
    /// 3. Verify CharacterRefsGenerated stage completes
    /// 4. Verify ImagesGenerated stage with 2 variants
    /// 5. Verify final 11 videos have different scene image sets based on variant assignment
    /// </summary>
    [Fact(Skip = "Long-running integration test - run manually against live services")]
    public async Task FullPipeline_BhagavadGita_ProducesElevenVideosWithVariants()
    {
        // ════════════════════════════════════════════════════════════════════════════════════
        // ARRANGE: Prepare the pipeline request for Bhagavad Gita
        // ════════════════════════════════════════════════════════════════════════════════════
        var request = new StartPipelineRequest
        {
            Topic = "Bhagavad Gita: Chapter 2 - The Yoga of Knowledge (Sankhya Yoga)",
            Niche = "VedasAndUpanishads",
            ToneStyle = "Educational, engaging, respectful of sacred tradition",
            TargetDurationMinutes = 8
        };

        // ════════════════════════════════════════════════════════════════════════════════════
        // ACT: Start the pipeline
        // ════════════════════════════════════════════════════════════════════════════════════
        var startResponse = await _httpClient.PostAsJsonAsync("/api/pipeline/start", request, _jsonOptions);
        startResponse.EnsureSuccessStatusCode();

        var startResult = await startResponse.Content.ReadFromJsonAsync<ApiResponse<PipelineJob>>(_jsonOptions);
        startResult.Should().NotBeNull();
        startResult!.Success.Should().BeTrue("Pipeline should start successfully");
        startResult.Data.Should().NotBeNull();

        var jobId = startResult.Data!.Id;
        Console.WriteLine($"Pipeline started with Job ID: {jobId}");

        // ════════════════════════════════════════════════════════════════════════════════════
        // ACT: Poll through all stages
        // ════════════════════════════════════════════════════════════════════════════════════
        var stagesReached = new HashSet<ContentStatus>();
        PipelineJob? finalJob = null;
        var maxPolls = 360; // 30 minutes with 5-second intervals
        var pollCount = 0;

        while (pollCount < maxPolls)
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            pollCount++;

            var statusResponse = await _httpClient.GetFromJsonAsync<ApiResponse<PipelineJob>>(
                $"/api/pipeline/status/{jobId}", _jsonOptions);

            statusResponse.Should().NotBeNull();
            var job = statusResponse!.Data;
            job.Should().NotBeNull();

            var currentStatus = job!.ContentStatus;
            if (!stagesReached.Contains(currentStatus))
            {
                stagesReached.Add(currentStatus);
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Stage reached: {currentStatus}");
            }

            // ════════════════════════════════════════════════════════════════════════════════
            // ASSERT: Verify CharacterRefsGenerated stage
            // ════════════════════════════════════════════════════════════════════════════════
            if (currentStatus >= ContentStatus.CharacterRefsGenerated)
            {
                job.CharacterReferences.Should().NotBeEmpty(
                    "Character references should be generated at CharacterRefsGenerated stage");
                
                foreach (var charRef in job.CharacterReferences)
                {
                    charRef.CharacterId.Should().NotBeNullOrEmpty();
                    charRef.CharacterName.Should().NotBeNullOrEmpty();
                    charRef.ReferenceImageUrl.Should().NotBeNullOrEmpty(
                        $"Character {charRef.CharacterName} should have reference image URL");
                }
                Console.WriteLine($"  → {job.CharacterReferences.Count} character references verified");
            }

            // ════════════════════════════════════════════════════════════════════════════════
            // ASSERT: Verify ImagesGenerated stage with 2 variants
            // ════════════════════════════════════════════════════════════════════════════════
            if (currentStatus >= ContentStatus.ImagesGenerated)
            {
                job.SceneImagesByVariant.Should().NotBeEmpty(
                    "Scene images by variant should exist at ImagesGenerated stage");
                
                // Verify exactly 2 variants exist
                job.SceneImagesByVariant.Keys.Should().BeEquivalentTo([1, 2],
                    "Exactly 2 variants (1 and 2) should be generated");
                
                var variant1Images = job.SceneImagesByVariant[1];
                var variant2Images = job.SceneImagesByVariant[2];
                
                variant1Images.Should().NotBeEmpty("Variant 1 should have scene images");
                variant2Images.Should().NotBeEmpty("Variant 2 should have scene images");
                
                // Both variants should have the same number of scenes
                variant1Images.Count.Should().Be(variant2Images.Count,
                    "Both variants should have equal number of scene images");
                
                // Verify each scene has images in both variants
                var sceneNumbers1 = variant1Images.Select(img => img.SceneNumber).OrderBy(n => n).ToList();
                var sceneNumbers2 = variant2Images.Select(img => img.SceneNumber).OrderBy(n => n).ToList();
                sceneNumbers1.Should().BeEquivalentTo(sceneNumbers2,
                    "Both variants should cover the same scenes");
                
                // Verify images are different between variants
                foreach (var scene1 in variant1Images)
                {
                    var scene2 = variant2Images.First(s => s.SceneNumber == scene1.SceneNumber);
                    scene1.ImageUrl.Should().NotBe(scene2.ImageUrl,
                        $"Scene {scene1.SceneNumber} should have different images in each variant");
                }
                
                Console.WriteLine($"  → {variant1Images.Count} scenes verified with 2 variants each");
            }

            // Check for terminal states
            if (currentStatus == ContentStatus.InReview ||
                currentStatus == ContentStatus.Published ||
                currentStatus == ContentStatus.Failed)
            {
                finalJob = job;
                break;
            }
        }

        // ════════════════════════════════════════════════════════════════════════════════════
        // ASSERT: Final state verification
        // ════════════════════════════════════════════════════════════════════════════════════
        finalJob.Should().NotBeNull("Pipeline should reach a terminal state");
        finalJob!.ContentStatus.Should().NotBe(ContentStatus.Failed,
            $"Pipeline should not fail. Error: {finalJob.ErrorMessage}");

        // Verify all expected stages were reached
        var expectedStages = new[]
        {
            ContentStatus.Draft,
            ContentStatus.ScriptGenerated,
            ContentStatus.CharacterRefsGenerated,
            ContentStatus.ImagesGenerated,
            ContentStatus.TranslationComplete,
            ContentStatus.NarrationGenerated,
            ContentStatus.BGMSelected,
            ContentStatus.AudioMixed,
            ContentStatus.VideosRendered,
            ContentStatus.ThumbnailsReady,
            ContentStatus.InReview
        };

        foreach (var stage in expectedStages)
        {
            stagesReached.Should().Contain(stage, $"Pipeline should have reached {stage} stage");
        }

        // ════════════════════════════════════════════════════════════════════════════════════
        // ASSERT: Verify 11 videos with variant assignment
        // ════════════════════════════════════════════════════════════════════════════════════
        finalJob.LanguageVariants.Should().HaveCount(11,
            "Pipeline should produce 11 language variants");

        // Verify each language has a video
        foreach (var lang in ExpectedLanguages)
        {
            var variant = finalJob.LanguageVariants.FirstOrDefault(v => 
                v.Language.ToString().Equals(lang, StringComparison.OrdinalIgnoreCase));
            variant.Should().NotBeNull($"Should have variant for language {lang}");
            variant!.VideoFilePath.Should().NotBeNullOrEmpty(
                $"Video file path should exist for {lang}");
        }

        // ════════════════════════════════════════════════════════════════════════════════════
        // ASSERT: Verify videos use different variant image sets
        // ════════════════════════════════════════════════════════════════════════════════════
        var variantAssignments = finalJob.LanguageVariants
            .Where(v => v.AssignedVariant.HasValue)
            .GroupBy(v => v.AssignedVariant!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Should have languages assigned to both variants for YouTube-safe distribution
        variantAssignments.Should().ContainKey(1, "Some languages should use variant 1");
        variantAssignments.Should().ContainKey(2, "Some languages should use variant 2");

        // Neither variant should have all languages (for uniqueness)
        variantAssignments[1].Count.Should().BeLessThan(11,
            "Variant 1 should not have all 11 languages");
        variantAssignments[2].Count.Should().BeLessThan(11,
            "Variant 2 should not have all 11 languages");

        Console.WriteLine($"\n═══ PIPELINE TEST COMPLETED SUCCESSFULLY ═══");
        Console.WriteLine($"Job ID: {jobId}");
        Console.WriteLine($"Final Status: {finalJob.ContentStatus}");
        Console.WriteLine($"Total stages reached: {stagesReached.Count}");
        Console.WriteLine($"Character references: {finalJob.CharacterReferences.Count}");
        Console.WriteLine($"Scenes per variant: {finalJob.SceneImagesByVariant[1].Count}");
        Console.WriteLine($"Languages with variant 1: {variantAssignments[1].Count}");
        Console.WriteLine($"Languages with variant 2: {variantAssignments[2].Count}");
        Console.WriteLine($"Total videos: {finalJob.LanguageVariants.Count}");
    }

    /// <summary>
    /// Quick smoke test to verify the pipeline can start successfully.
    /// </summary>
    [Fact]
    public async Task StartPipeline_BhagavadGita_ReturnsJobId()
    {
        // Arrange - controller expects CreatePipelineJobRequest
        // (Topic, Niche, ToneStyle, PrimaryLanguage, DurationMinutes).
        // Orchestrator's JSON stack uses numeric enum values, so we send ints.
        var request = new
        {
            Topic = "Bhagavad Gita: Chapter 2 - The Yoga of Knowledge (Sankhya Yoga)",
            Niche = (int)Niche.VedasAndUpanishads,
            ToneStyle = "Educational, engaging, respectful of sacred tradition",
            PrimaryLanguage = (int)Language.Telugu,
            DurationMinutes = 8
        };

        // Act
        var response = await _httpClient.PostAsJsonAsync("/api/pipeline/jobs", request, _jsonOptions);

        // Assert - controller returns 202 Accepted with ApiResponse<CreateJobResponse>
        response.StatusCode.Should().BeOneOf(
            System.Net.HttpStatusCode.Accepted,
            System.Net.HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        root.GetProperty("success").GetBoolean().Should().BeTrue();
        var data = root.GetProperty("data");
        data.GetProperty("jobId").GetGuid().Should().NotBe(Guid.Empty);
        data.GetProperty("topic").GetString().Should().Contain("Bhagavad Gita");
    }

    /// <summary>
    /// Test that character reference generation produces valid portraits.
    /// </summary>
    [Fact(Skip = "Requires running services")]
    public async Task Pipeline_CharacterRefsGenerated_HasValidPortraits()
    {
        // Start pipeline
        var request = new StartPipelineRequest
        {
            Topic = "Bhagavad Gita: Krishna and Arjuna's dialogue on duty",
            Niche = "VedasAndUpanishads",
            TargetDurationMinutes = 5
        };

        var startResponse = await _httpClient.PostAsJsonAsync("/api/pipeline/start", request, _jsonOptions);
        startResponse.EnsureSuccessStatusCode();
        var startResult = await startResponse.Content.ReadFromJsonAsync<ApiResponse<PipelineJob>>(_jsonOptions);
        var jobId = startResult!.Data!.Id;

        // Poll until CharacterRefsGenerated
        PipelineJob? job = null;
        for (int i = 0; i < 60; i++) // 5 minutes
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            var statusResponse = await _httpClient.GetFromJsonAsync<ApiResponse<PipelineJob>>(
                $"/api/pipeline/status/{jobId}", _jsonOptions);
            job = statusResponse?.Data;
            
            if (job?.ContentStatus >= ContentStatus.CharacterRefsGenerated)
                break;
        }

        // Assert
        job.Should().NotBeNull();
        ((int)job!.ContentStatus).Should().BeGreaterThanOrEqualTo((int)ContentStatus.CharacterRefsGenerated);
        job.CharacterReferences.Should().NotBeEmpty();
        
        // Verify Krishna and Arjuna are likely present (given the topic)
        job.CharacterReferences.Should().Contain(c => 
            c.CharacterName.Contains("Krishna", StringComparison.OrdinalIgnoreCase) ||
            c.CharacterName.Contains("Arjuna", StringComparison.OrdinalIgnoreCase),
            "Bhagavad Gita script should include Krishna or Arjuna");
    }

    /// <summary>
    /// Test that scene images are generated with exactly 2 variants.
    /// </summary>
    [Fact(Skip = "Requires running services")]
    public async Task Pipeline_ImagesGenerated_HasTwoVariantsPerScene()
    {
        // Start pipeline
        var request = new StartPipelineRequest
        {
            Topic = "Bhagavad Gita: The chariot analogy of the soul",
            Niche = "VedasAndUpanishads",
            TargetDurationMinutes = 5
        };

        var startResponse = await _httpClient.PostAsJsonAsync("/api/pipeline/start", request, _jsonOptions);
        startResponse.EnsureSuccessStatusCode();
        var startResult = await startResponse.Content.ReadFromJsonAsync<ApiResponse<PipelineJob>>(_jsonOptions);
        var jobId = startResult!.Data!.Id;

        // Poll until ImagesGenerated
        PipelineJob? job = null;
        for (int i = 0; i < 120; i++) // 10 minutes
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            var statusResponse = await _httpClient.GetFromJsonAsync<ApiResponse<PipelineJob>>(
                $"/api/pipeline/status/{jobId}", _jsonOptions);
            job = statusResponse?.Data;
            
            if (job?.ContentStatus >= ContentStatus.ImagesGenerated)
                break;
        }

        // Assert
        job.Should().NotBeNull();
        ((int)job!.ContentStatus).Should().BeGreaterThanOrEqualTo((int)ContentStatus.ImagesGenerated);
        
        // Verify 2 variants
        job.SceneImagesByVariant.Should().HaveCount(2);
        job.SceneImagesByVariant.Should().ContainKey(1);
        job.SceneImagesByVariant.Should().ContainKey(2);
        
        // Verify variants have different images
        var variant1 = job.SceneImagesByVariant[1];
        var variant2 = job.SceneImagesByVariant[2];
        
        variant1.Count.Should().Be(variant2.Count);
        
        for (int i = 0; i < variant1.Count; i++)
        {
            var img1 = variant1[i];
            var img2 = variant2.First(x => x.SceneNumber == img1.SceneNumber);
            img1.ImageUrl.Should().NotBe(img2.ImageUrl,
                $"Scene {img1.SceneNumber} should have unique images per variant");
        }
    }

    /// <summary>
    /// Test that final videos are assigned different variants for YouTube uniqueness.
    /// </summary>
    [Fact(Skip = "Requires running services")]
    public async Task Pipeline_VideosRendered_HaveVariantAssignment()
    {
        // This test verifies the ChannelVariantMap assignment
        // Start pipeline and wait for VideosRendered stage
        var request = new StartPipelineRequest
        {
            Topic = "Bhagavad Gita: The meaning of Karma Yoga",
            Niche = "VedasAndUpanishads",
            TargetDurationMinutes = 5
        };

        var startResponse = await _httpClient.PostAsJsonAsync("/api/pipeline/start", request, _jsonOptions);
        startResponse.EnsureSuccessStatusCode();
        var startResult = await startResponse.Content.ReadFromJsonAsync<ApiResponse<PipelineJob>>(_jsonOptions);
        var jobId = startResult!.Data!.Id;

        // Poll until VideosRendered
        PipelineJob? job = null;
        for (int i = 0; i < 360; i++) // 30 minutes
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            var statusResponse = await _httpClient.GetFromJsonAsync<ApiResponse<PipelineJob>>(
                $"/api/pipeline/status/{jobId}", _jsonOptions);
            job = statusResponse?.Data;
            
            if (job?.ContentStatus >= ContentStatus.VideosRendered ||
                job?.ContentStatus == ContentStatus.Failed)
                break;
        }

        // Assert
        job.Should().NotBeNull();
        job!.ContentStatus.Should().NotBe(ContentStatus.Failed);
        ((int)job.ContentStatus).Should().BeGreaterThanOrEqualTo((int)ContentStatus.VideosRendered);
        
        // Verify 11 videos
        job.LanguageVariants.Should().HaveCount(11);
        
        // Verify variant assignments
        var variant1Languages = job.LanguageVariants.Where(v => v.AssignedVariant == 1).ToList();
        var variant2Languages = job.LanguageVariants.Where(v => v.AssignedVariant == 2).ToList();
        
        // Both variants should be used
        variant1Languages.Should().NotBeEmpty("Some languages should use variant 1");
        variant2Languages.Should().NotBeEmpty("Some languages should use variant 2");
        
        // Total should be 11
        (variant1Languages.Count + variant2Languages.Count).Should().Be(11);
        
        // Verify videos exist
        foreach (var variant in job.LanguageVariants)
        {
            variant.VideoFilePath.Should().NotBeNullOrEmpty(
                $"Video should exist for {variant.Language}");
        }
    }
}

// ════════════════════════════════════════════════════════════════════════════════════════════════
// DTOs for API communication
// ════════════════════════════════════════════════════════════════════════════════════════════════

public class StartPipelineRequest
{
    public string Topic { get; set; } = string.Empty;
    public string Niche { get; set; } = "MoralStories";
    public string ToneStyle { get; set; } = "Educational, engaging";
    public int TargetDurationMinutes { get; set; } = 8;
}

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? Error { get; set; }
}
