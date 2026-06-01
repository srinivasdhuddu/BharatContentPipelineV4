namespace SharedLibrary.Security;

/// <summary>
/// SEC.3 — Locked role taxonomy for the entire pipeline.
/// Order is intentional (Viewer = least-privilege, Admin = full).
/// Higher roles inherit lower-role permissions via <see cref="Hierarchy"/>.
///
/// Per-route mapping is enforced via <c>[Authorize(Roles = …)]</c>.  The Angular
/// shell hides UI a user's role can't trigger (see `client/src/app/core/auth`).
/// </summary>
public static class BharatRoles
{
    public const string Viewer   = "Viewer";
    public const string Reviewer = "Reviewer";
    public const string Editor   = "Editor";
    public const string Operator = "Operator";
    public const string Admin    = "Admin";

    public static readonly IReadOnlyList<string> All =
        [Viewer, Reviewer, Editor, Operator, Admin];

    /// <summary>
    /// Inheritance graph.  e.g. <c>Hierarchy[Admin]</c> contains every role.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Hierarchy =
        new Dictionary<string, IReadOnlySet<string>>
        {
            [Viewer]   = new HashSet<string> { Viewer },
            [Reviewer] = new HashSet<string> { Viewer, Reviewer },
            [Editor]   = new HashSet<string> { Viewer, Reviewer, Editor },
            [Operator] = new HashSet<string> { Viewer, Reviewer, Editor, Operator },
            [Admin]    = new HashSet<string> { Viewer, Reviewer, Editor, Operator, Admin },
        };

    public static bool IsKnown(string role) => All.Contains(role);
    public static bool Allows(string actorRole, string requiredRole)
        => Hierarchy.TryGetValue(actorRole, out var set) && set.Contains(requiredRole);

    // ----------------------------------------------------------------------
    // P1.6.1 — CSV constants for [Authorize(Roles = ...)] with hierarchy.
    // ASP.NET's Roles attribute is an OR-list; to honor the hierarchy we list
    // the floor role and every role above it. Reason-trace Ns: cinema.prelaunch.auth.
    // ----------------------------------------------------------------------

    /// <summary>Any authenticated principal with a known role.</summary>
    public const string ViewerOrAbove   = "Viewer,Reviewer,Editor,Operator,Admin";

    /// <summary>Reviewer floor — moderation / approval read+write.</summary>
    public const string ReviewerOrAbove = "Reviewer,Editor,Operator,Admin";

    /// <summary>Editor floor — content authoring / asset+scene mutation.</summary>
    public const string EditorOrAbove   = "Editor,Operator,Admin";

    /// <summary>Operator floor — pipeline run / orchestration / publish.</summary>
    public const string OperatorOrAbove = "Operator,Admin";

    /// <summary>Admin only — privacy/provenance/cost/internals.</summary>
    public const string AdminOnly       = "Admin";
}

/// <summary>
/// Conventional HTTP header names propagated by <c>ApiGateway/Auth/BharatAuth.cs</c>
/// to every downstream microservice (after JWT validation).
/// </summary>
public static class BharatAuthHeaders
{
    public const string User          = "X-Bharat-User";
    public const string Roles         = "X-Bharat-Roles";
    public const string CorrelationId = "X-Correlation-Id";
    public const string ServiceToken  = "X-Bharat-ServiceToken";

    /// <summary>
    /// P1.6 — Tenant id propagated by the gateway to downstream services
    /// (sourced from the JWT <c>tid</c> claim or custom <c>tenant_id</c>
    /// claim). Used by the per-tenant rate-limit partition.
    /// </summary>
    public const string Tenant        = "X-Bharat-Tenant";
}
