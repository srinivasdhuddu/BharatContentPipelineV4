// P1.4 — test-only fixtures for Intent E48 admission tests.
// Previously these constants lived on production type
// OperatorIntentReceipt (see commit history pre-P1.4). They were
// only consumed by tests, so they belong here.
//
// Reason-trace Ns: cinema.prelaunch.fixture-purge.

namespace IntegrationTests.Fixtures;

internal static class IntentTestFixtures
{
    /// <summary>
    /// Default fixed UTC for OperatorIntent tests per
    /// Lock-Practice Charter clause 10
    /// (<c>2026-05-04T12:00:00Z</c>).
    /// </summary>
    public const string FixedUtc = "2026-05-04T12:00:00Z";
}
