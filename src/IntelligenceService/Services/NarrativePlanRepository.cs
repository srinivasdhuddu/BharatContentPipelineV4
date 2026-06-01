using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Narrative.Script;

namespace IntelligenceService.Services;

/// <summary>EF Core implementation of <see cref="INarrativePlanRepository"/>.</summary>
public sealed class NarrativePlanRepository : INarrativePlanRepository
{
    private readonly IntelDbContext _db;

    public NarrativePlanRepository(IntelDbContext db) => _db = db;

    public async Task<NarrativePlanEntity> UpsertAsync(NarrativePlan plan, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var planId = TryParseGuid(plan.Id) ?? Guid.NewGuid();
        var now = DateTime.UtcNow;

        // Upsert root.
        var root = await _db.NarrativePlans.FirstOrDefaultAsync(p => p.Id == planId, ct);
        if (root is null)
        {
            root = new NarrativePlanEntity
            {
                Id = planId,
                Title = plan.Title,
                OneLineSentence = plan.OneLineSentence,
                TotalDurationSeconds = plan.TotalDurationSeconds,
                ContentHash = ComputeContentHash(plan),
                CreatedAt = now,
                UpdatedAt = now,
            };
            _db.NarrativePlans.Add(root);
        }
        else
        {
            root.Title = plan.Title;
            root.OneLineSentence = plan.OneLineSentence;
            root.TotalDurationSeconds = plan.TotalDurationSeconds;
            root.ContentHash = ComputeContentHash(plan);
            root.UpdatedAt = now;

            // Replace child collections wholesale — this is a small aggregate.
            await PurgeChildrenAsync(planId, ct);
        }

        // Insert nodes + edges from the ENG.
        foreach (var node in plan.Graph.Nodes)
        {
            _db.NarrativeNodes.Add(new NarrativeNodeEntity
            {
                Id = Guid.NewGuid(),
                NarrativePlanId = planId,
                NodeKey = node.Id,
                NodeType = (int)node.Type,
                Phase = (int)node.Phase,
                DurationSeconds = node.DurationSeconds,
                Emotion = node.Emotion,
                CharactersCsv = string.Join(",", node.Characters),
                PayloadJson = node.Payload.Tags is { Count: > 0 } tags
                    ? JsonSerializer.Serialize(tags)
                    : null,
                CreatedAt = now,
            });
        }

        foreach (var edge in plan.Graph.Edges)
        {
            _db.NarrativeEdges.Add(new NarrativeEdgeEntity
            {
                Id = Guid.NewGuid(),
                NarrativePlanId = planId,
                FromNodeKey = edge.FromNodeId,
                ToNodeKey = edge.ToNodeId,
                EdgeKind = (int)edge.Kind,
                Dependency = (int)edge.Dependency,
                Rule = edge.Rule,
                CreatedAt = now,
            });
        }

        // Insert scenes + beats.
        foreach (var scene in plan.Scenes)
        {
            var sceneId = Guid.NewGuid();
            _db.ScriptScenes.Add(new ScriptSceneEntity
            {
                Id = sceneId,
                NarrativePlanId = planId,
                SceneKey = scene.Id,
                OrderInPlan = scene.OrderInPlan,
                Title = scene.Title,
                DurationSeconds = scene.DurationSeconds,
                Phase = (int)scene.Phase,
                Emotion = scene.Emotion,
                CharactersCsv = string.Join(",", scene.CharacterIds),
                NarrativeNodeKey = scene.NarrativeNodeId,
                CreatedAt = now,
            });

            foreach (var beat in scene.Beats)
            {
                _db.Beats.Add(new BeatEntity
                {
                    Id = Guid.NewGuid(),
                    NarrativePlanId = planId,
                    ScriptSceneId = sceneId,
                    BeatKey = beat.Id,
                    OrderInScene = beat.OrderInScene,
                    Kind = (int)beat.Kind,
                    DurationSeconds = beat.DurationSeconds,
                    Emotion = beat.Emotion,
                    CharactersCsv = string.Join(",", beat.CharacterIds),
                    DialogueText = beat.DialogueText,
                    ActionDescription = beat.ActionDescription,
                    VisualDescription = beat.VisualDescription,
                    NarrativeNodeKey = beat.NarrativeNodeId,
                    CreatedAt = now,
                });
            }
        }

        // Audit trail.
        _db.AuditTrailEntries.Add(new AuditTrailEntryEntity
        {
            Id = Guid.NewGuid(),
            Operation = "narrative-plan.upsert",
            AggregateId = planId,
            Actor = "system",
            PayloadJson = JsonSerializer.Serialize(new
            {
                title = plan.Title,
                sceneCount = plan.Scenes.Count,
                nodeCount = plan.Graph.Nodes.Count,
                edgeCount = plan.Graph.Edges.Count,
                contentHash = root.ContentHash,
            }),
            CreatedAt = now,
        });

        await _db.SaveChangesAsync(ct);
        return root;
    }

    public Task<NarrativePlanEntity?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.NarrativePlans.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<ScriptSceneEntity>> GetScenesAsync(Guid planId, CancellationToken ct = default) =>
        await _db.ScriptScenes
            .Where(s => s.NarrativePlanId == planId)
            .OrderBy(s => s.OrderInPlan)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<BeatEntity>> GetBeatsAsync(Guid planId, CancellationToken ct = default) =>
        await _db.Beats
            .Where(b => b.NarrativePlanId == planId)
            .OrderBy(b => b.ScriptSceneId)
            .ThenBy(b => b.OrderInScene)
            .ToListAsync(ct);

    // ──────────────────────────────────────────────────────────────────────

    private async Task PurgeChildrenAsync(Guid planId, CancellationToken ct)
    {
        var nodes  = await _db.NarrativeNodes.Where(x => x.NarrativePlanId == planId).ToListAsync(ct);
        var edges  = await _db.NarrativeEdges.Where(x => x.NarrativePlanId == planId).ToListAsync(ct);
        var scenes = await _db.ScriptScenes.Where(x => x.NarrativePlanId == planId).ToListAsync(ct);
        var beats  = await _db.Beats.Where(x => x.NarrativePlanId == planId).ToListAsync(ct);
        _db.NarrativeNodes.RemoveRange(nodes);
        _db.NarrativeEdges.RemoveRange(edges);
        _db.ScriptScenes.RemoveRange(scenes);
        _db.Beats.RemoveRange(beats);
    }

    private static Guid? TryParseGuid(string s) =>
        Guid.TryParse(s, out var g) ? g : null;

    /// <summary>
    /// Deterministic SHA-256 over a canonical projection of the plan. Same plan ⇒ same hash.
    /// Used for content-addressable replay and dedupe.
    /// </summary>
    private static string ComputeContentHash(NarrativePlan plan)
    {
        var canonical = new
        {
            title = plan.Title,
            sentence = plan.OneLineSentence,
            duration = plan.TotalDurationSeconds,
            nodes = plan.Graph.Nodes
                .Select(n => new
                {
                    id = n.Id,
                    type = (int)n.Type,
                    phase = (int)n.Phase,
                    dur = n.DurationSeconds,
                    emo = n.Emotion,
                    chars = n.Characters.OrderBy(c => c, StringComparer.Ordinal).ToArray(),
                })
                .OrderBy(n => n.id, StringComparer.Ordinal)
                .ToArray(),
            edges = plan.Graph.Edges
                .Select(e => new
                {
                    f = e.FromNodeId,
                    t = e.ToNodeId,
                    k = (int)e.Kind,
                    d = (int)e.Dependency,
                    r = e.Rule,
                })
                .OrderBy(e => e.f, StringComparer.Ordinal)
                .ThenBy(e => e.t, StringComparer.Ordinal)
                .ToArray(),
            scenes = plan.Scenes
                .Select(s => new
                {
                    id = s.Id,
                    order = s.OrderInPlan,
                    title = s.Title,
                    dur = s.DurationSeconds,
                    phase = (int)s.Phase,
                    emo = s.Emotion,
                    beats = s.Beats.Select(b => new
                    {
                        id = b.Id,
                        order = b.OrderInScene,
                        kind = (int)b.Kind,
                        dur = b.DurationSeconds,
                        emo = b.Emotion,
                    }).ToArray(),
                })
                .OrderBy(s => s.order)
                .ToArray(),
        };

        var json = JsonSerializer.Serialize(canonical, new JsonSerializerOptions { WriteIndented = false });
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes);
    }
}
