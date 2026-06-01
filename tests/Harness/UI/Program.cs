// HARNESS.8 — Razor Pages dashboard launcher (placeholder).
//
// This file is intentionally inert so that `tests/Harness/Harness.csproj` remains a pure
// xUnit test library on `Microsoft.NET.Sdk` (without `Microsoft.NET.Sdk.Web`, which would
// shadow `dotnet test` discovery and conflict with ADR-0007's single-project mandate).
//
// The dashboard scaffold lives at `tests/Harness/UI/Pages/Index.cshtml`.  When HARNESS.7
// wires up `WebApplicationFactory<Program>` against real services, the dashboard will be
// hosted as a side-loaded minimal API inside `HarnessFixture.InitializeAsync()` — it does
// NOT need to be the test assembly's entry point.

namespace BharatHarness.UI;

internal static class HarnessUiEntryPoint
{
    public const string Url = "http://localhost:5050/";
}
