namespace SharedLibrary.Models.Database;

/// <summary>
/// Cost tracking entity - tracks API costs per language job.
/// Important for budgeting and billing.
/// </summary>
public class CostTrackingEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LanguageJobId { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // STAGE COSTS (USD)
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Script generation cost (OpenAI/Claude)</summary>
    public decimal ScriptCostUsd { get; set; }
    
    /// <summary>Translation cost (Azure/DeepL)</summary>
    public decimal TranslationCostUsd { get; set; }
    
    /// <summary>Voice synthesis cost (ElevenLabs)</summary> // LAW-6-FALLBACK-OK
    public decimal VoiceCostUsd { get; set; }
    
    /// <summary>Video generation cost (HeyGen/processing)</summary>
    public decimal VideoCostUsd { get; set; }
    
    /// <summary>Storage cost (if applicable)</summary>
    public decimal StorageCostUsd { get; set; }
    
    /// <summary>Other/miscellaneous costs</summary>
    public decimal OtherCostUsd { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // COMPUTED TOTALS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Total estimated cost (before completion)</summary>
    public decimal TotalEstimatedUsd { get; set; }
    
    /// <summary>Total actual cost (after completion)</summary>
    public decimal TotalActualUsd { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // USAGE METRICS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Tokens consumed (script generation)</summary>
    public int TokensConsumed { get; set; }
    
    /// <summary>Characters translated</summary>
    public int CharactersTranslated { get; set; }
    
    /// <summary>Voice characters synthesized</summary>
    public int VoiceCharactersSynthesized { get; set; }
    
    /// <summary>Video duration generated (seconds)</summary>
    public double VideoDurationGenerated { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // RETRY COSTS
    // ══════════════════════════════════════════════════════════════════════════
    
    /// <summary>Additional cost from retries</summary>
    public decimal RetryCostUsd { get; set; }
    
    /// <summary>Number of retry attempts</summary>
    public int RetryAttempts { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // TIMESTAMPS
    // ══════════════════════════════════════════════════════════════════════════
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    // ══════════════════════════════════════════════════════════════════════════
    // NAVIGATION
    // ══════════════════════════════════════════════════════════════════════════
    
    public LanguageJobEntity? LanguageJob { get; set; }
}
