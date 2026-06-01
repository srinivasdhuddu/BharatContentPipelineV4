using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class UrgencyCalibratorTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => UrgencyCalibrator.Calibrate(null!));

    [Fact]
    public void Negative_count_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => UrgencyCalibrator.Calibrate(new[] { 1, -1, 2 }));

    [Fact]
    public void Too_few_samples_returns_safe_defaults_invalid()
    {
        var r = UrgencyCalibrator.Calibrate(new[] { 1, 2 });
        Assert.False(r.IsCalibrationValid);
        Assert.True(r.UrgentThreshold > r.RecommendedThreshold);
    }

    [Fact]
    public void Calibrates_to_percentile_thresholds()
    {
        // 0..9 sorted; p33 ~ index 2 → value 2; p66 ~ index 5 → value 5.
        var r = UrgencyCalibrator.Calibrate(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 });
        Assert.True(r.IsCalibrationValid);
        Assert.Equal(3, r.RecommendedThreshold);
        Assert.Equal(6, r.UrgentThreshold);
    }

    [Fact]
    public void Bucket_uses_calibration_thresholds()
    {
        var r = UrgencyCalibrator.Calibrate(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 });
        Assert.Equal(RecommendationUrgency.Advisory,    UrgencyCalibrator.Bucket(0, r));
        Assert.Equal(RecommendationUrgency.Recommended, UrgencyCalibrator.Bucket(3, r));
        Assert.Equal(RecommendationUrgency.Urgent,      UrgencyCalibrator.Bucket(9, r));
    }

    [Fact]
    public void Bucket_null_throws()
        => Assert.Throws<ArgumentNullException>(() => UrgencyCalibrator.Bucket(0, null!));

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = UrgencyCalibrator.Calibrate(new[] { 1, 2, 3 });
        Assert.Contains("VL.cog.urgency-cal", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] { 0, 5, 1, 9, 3, 7, 2 };
        var a = UrgencyCalibrator.Calibrate(input);
        var b = UrgencyCalibrator.Calibrate(input);
        Assert.Equal(a.RecommendedThreshold, b.RecommendedThreshold);
        Assert.Equal(a.UrgentThreshold, b.UrgentThreshold);
    }
}
