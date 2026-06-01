namespace OrchestratorService.Data;

/// <summary>
/// EF entity backing the append-only <c>JobEvents</c> table for the V3.1
/// event-sourced orchestrator. Writes are performed through
/// <c>SqlJobEventStore</c>; never update or delete rows directly.
/// </summary>
public class JobEventEntity
{
    public long Id { get; set; }                          // identity

    public Guid JobId { get; set; }
    public long Sequence { get; set; }                    // 1-based per-job monotonic

    public string Type { get; set; } = string.Empty;      // JobEventTypes.*

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string PayloadJson { get; set; } = string.Empty;

    public int? WorldStateVersion { get; set; }
}
