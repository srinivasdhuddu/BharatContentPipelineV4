using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DataCompletenessAuditorTests
{
    [Fact]
    public void Audit_NullRecords_Throws() =>
        Assert.Throws<ArgumentNullException>(() =>
            DataCompletenessAuditor.Audit(null!, Array.Empty<string>(), Array.Empty<FieldClaim>()));

    [Fact]
    public void Audit_NullFields_Throws() =>
        Assert.Throws<ArgumentNullException>(() =>
            DataCompletenessAuditor.Audit(Array.Empty<string>(), null!, Array.Empty<FieldClaim>()));

    [Fact]
    public void Audit_NullClaims_Throws() =>
        Assert.Throws<ArgumentNullException>(() =>
            DataCompletenessAuditor.Audit(Array.Empty<string>(), Array.Empty<string>(), null!));

    [Fact]
    public void Audit_BadMinRatio_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DataCompletenessAuditor.Audit(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<FieldClaim>(), 1.5));

    [Fact]
    public void Claim_BlankRecordId_Throws() =>
        Assert.Throws<ArgumentException>(() => new FieldClaim("", "f"));

    [Fact]
    public void Audit_AllFieldsPresent_FullCoverage()
    {
        var records = new[] { "r1" };
        var fields = new[] { "a", "b" };
        var claims = new[] { new FieldClaim("r1", "a"), new FieldClaim("r1", "b") };
        var report = DataCompletenessAuditor.Audit(records, fields, claims);
        Assert.Equal(1.0, report.OverallRatio, 5);
        Assert.Equal(0, report.GapCount);
        Assert.Contains("VL.cog.completeness", report.Reason);
    }

    [Fact]
    public void Audit_MissingFieldsReported()
    {
        var records = new[] { "r1" };
        var fields = new[] { "a", "b", "c" };
        var claims = new[] { new FieldClaim("r1", "a") };
        var report = DataCompletenessAuditor.Audit(records, fields, claims);
        var rec = report.Records[0];
        Assert.Equal(1, rec.Filled);
        Assert.Contains("b", rec.Missing);
        Assert.Contains("c", rec.Missing);
    }

    [Fact]
    public void Audit_GapsBelowMinRatio()
    {
        var records = new[] { "r1", "r2" };
        var fields = new[] { "a", "b" };
        var claims = new[] { new FieldClaim("r1", "a"), new FieldClaim("r1", "b"), new FieldClaim("r2", "a") };
        var report = DataCompletenessAuditor.Audit(records, fields, claims, minRatio: 1.0);
        Assert.Equal(1, report.GapCount);
        Assert.Equal("r2", report.Gaps[0].RecordId);
    }

    [Fact]
    public void Audit_FieldFillRateOrdered()
    {
        var records = new[] { "r1", "r2", "r3" };
        var fields = new[] { "weak", "strong" };
        var claims = new[]
        {
            new FieldClaim("r1", "strong"),
            new FieldClaim("r2", "strong"),
            new FieldClaim("r3", "strong"),
            new FieldClaim("r1", "weak"),
        };
        var report = DataCompletenessAuditor.Audit(records, fields, claims);
        Assert.Equal("weak", report.Fields[0].FieldName);
        Assert.Equal(1.0, report.Fields[1].FillRate, 5);
    }

    [Fact]
    public void Audit_OverallRatioComputed()
    {
        var records = new[] { "r1", "r2" };
        var fields = new[] { "a", "b" };
        var claims = new[] { new FieldClaim("r1", "a"), new FieldClaim("r2", "b") };
        var report = DataCompletenessAuditor.Audit(records, fields, claims);
        Assert.Equal(0.5, report.OverallRatio, 5);
    }
}
