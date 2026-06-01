// Domain contracts for AssetFactoryService (character + scene image generation).
// Physically located under Contracts/Asset/V1/ per CL.9 (Centralise message contracts).
// Namespace pinned to SharedLibrary.Models for backward compatibility with consumer using-directives.
// New Asset contracts going forward MUST use namespace SharedLibrary.Contracts.Asset.V1.
using System;
using System.Collections.Generic;

namespace SharedLibrary.Models
{
    // Characters
    public class Character
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Role { get; set; } = string.Empty;
        public string PersonalityExpression { get; set; } = string.Empty;
        public string CharacterId { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = string.Empty;
        public string PhysicalDescription { get; set; } = string.Empty;
        public string Clothing { get; set; } = string.Empty;
        public string DistinctiveFeatures { get; set; } = string.Empty;
        public string ArtStyleNotes { get; set; } = string.Empty;
        public string? ReferenceImageUrl { get; set; }
        public string? ReferenceImagePath { get; set; }
        public string? LocalFilePath { get; set; }
    }

    public class CharacterReferenceRequest
    {
        public Character Character { get; set; } = new();
        public string VisualArtStyle { get; set; } = string.Empty;
        public ContentNiche Niche { get; set; }
        public Guid ScriptId { get; set; }
    }

    public class CharacterReferenceResult
    {
        public string CharacterId { get; set; } = string.Empty;
        public string ReferenceImageUrl { get; set; } = string.Empty;
        public string LocalFilePath { get; set; } = string.Empty;
        public byte[] ImageBytes { get; set; } = Array.Empty<byte>();
    }

    // Scenes
    public class SceneDescription
    {
        public string NarrationSegment { get; set; } = string.Empty;
        public int DurationSeconds { get; set; }
        public double BGMVolumeLevel { get; set; }
        public int SceneNumber { get; set; }
        public string VisualDescription { get; set; } = string.Empty;
        public string SceneSetting { get; set; } = string.Empty;
        public List<string> CharactersInScene { get; set; } = new();
        public string CameraAngle { get; set; } = string.Empty;
        public string LightingMood { get; set; } = string.Empty;
        public MoodKeyword Mood { get; set; }
    }

    public class SceneImageRequest
    {
        public SceneDescription Scene { get; set; } = null!;
        public List<CharacterReferenceResult> CharactersInScene { get; set; } = new();
        public string VisualArtStyle { get; set; } = string.Empty;
        public ContentNiche Niche { get; set; }
        public MoodKeyword Mood { get; set; }
        public Guid ScriptId { get; set; }
        public int VariantNumber { get; set; }
        public int Width { get; set; } = 1536;
        public int Height { get; set; } = 1024;
    }

    public class SceneInfo
    {
        public int SceneNumber { get; set; }
        public int DurationSeconds { get; set; }
        public string Mood { get; set; } = string.Empty;
    }

    // Niche taxonomy (used by Asset, Bgm, Script, Render)
    public enum ContentNiche
    {
        HinduPhilosophy = 0,
        Vedas = 1,
        IndianHistory = 2,
        MoralStories = 3,
        TechForBharat = 4
    }
}
