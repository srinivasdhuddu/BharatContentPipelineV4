# ApiGateway — About

**Stack:** .NET 10 (C#)
**Role:** Single ingress for the entire Cinema OS service mesh.
**Status:** fleshed-out

## What's in this folder
- `ApiGateway.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.{Development,Production}.json`
- `Cors.cs` — CORS policy (dashboard at `localhost:4200`)
- `RateLimiting.cs` — global rate-limiting middleware
- `SwaggerAggregator.cs` — fan-in OpenAPI from every downstream service at `/docs`
- `Auth/` — JWT bearer + Azure AD (SEC.2)

## Entry point
`Program.cs` boots `WebApplication` on Kestrel `:8080`, registers `AddBharatGatewayAuth`, `AddBharatRateLimiting`, mounts Ocelot.

## Role in the pipeline
The **only** public-facing service. All client traffic (`client/`, `rcos-client/`, dashboards) lands here and Ocelot fans it out to the right microservice. No business logic lives here — gateway concerns only (auth, CORS, rate-limit, telemetry, doc aggregation).

## Notable
- Ocelot config drives routing (no hard-coded endpoint maps).
- Aggregated Swagger means a single docs URL for the whole mesh.

## Honest verdict
Real production-shaped gateway. Auth + rate-limit + CORS + aggregation all wired. Not a stub.
