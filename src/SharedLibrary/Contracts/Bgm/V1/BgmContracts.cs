// Domain contracts for BgmService (background music selection).
// Physically located under Contracts/Bgm/V1/ per CL.9 (Centralise message contracts).
// Namespace pinned to SharedLibrary.Models for backward compatibility with 149+ consumer using-directives.
// New BGM contracts going forward MUST use namespace SharedLibrary.Contracts.Bgm.V1.
using System;
using System.Collections.Generic;

namespace SharedLibrary.Models
{
    // Music
    public class BGMRequest
    {
        public MoodKeyword Mood { get; set; }
        public ContentNiche Niche { get; set; }
        public int DurationSeconds { get; set; }
        public string PreferredInstruments { get; set; } = string.Empty;
    }

    public class BGMTrack
    {
        public Guid TrackId { get; set; }
        public string TrackName { get; set; } = string.Empty;
        public string AudioFilePath { get; set; } = string.Empty;
        public string AudioUrl { get; set; } = string.Empty;
        public double Duration { get; set; }
        public MoodKeyword Mood { get; set; }
        public string Source { get; set; } = string.Empty;
        public string LicenseInfo { get; set; } = string.Empty;
        public List<string> Tags { get; set; } = new();
    }

    public enum MoodKeyword
    {
        Serene = 0,
        Devotional = 1,
        Dramatic = 2,
        Triumphant = 3,
        Mysterious = 4,
        Contemplative = 5,
        Epic = 6,
        Gentle = 7,
        Mystical = 8,
        Hopeful = 9
    }
}
