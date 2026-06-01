using System;

namespace IntelligenceService.Data.Entities;

/// <summary>BNOS — <c>intel.ScriptCharacters</c>. Many-to-many link between plans and characters.</summary>
public class ScriptCharacterEntity
{
    public Guid Id { get; set; }
    public Guid NarrativePlanId { get; set; }
    public Guid CharacterIdentityId { get; set; }

    /// <summary>Stable character key as used in <see cref="ScriptSceneEntity.CharactersCsv"/>.</summary>
    public string CharacterKey { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}
