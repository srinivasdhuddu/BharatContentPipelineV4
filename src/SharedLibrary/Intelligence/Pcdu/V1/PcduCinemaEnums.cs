// Bharat Cinema OS - Phase PCDU-4 - Substrate enums.
//
// Typed locked-cell axis enums for the Cinema OS substrate. All
// 221-matrix coordinates flow through these:
//
//   StoryCategory T1..T13      (03_OUTPUT_MATRIX.md §2)
//   NativityLane N1..N17       (03_OUTPUT_MATRIX.md §3, PENDING-LOCK)
//   OutputFormat F0..F30       (03_OUTPUT_MATRIX.md §5)
//   DimensionalStyle dim-*     (03_OUTPUT_MATRIX.md §6, 8 styles)
//   PerformanceContractTag     (03_OUTPUT_MATRIX.md §7, 8 attestations)
//
// The serialised string form (via JsonStringEnumConverter on
// .NET 10) is the canonical wire form embedded in signed PCDU
// payloads. Renaming any enum value is a charter-grade break.
//
// Reason-trace Ns for any code consuming these: producer's own
// Ns (e.g. "rcos.cinema.request").

namespace SharedLibrary.Intelligence.Pcdu.V1;

// 13 story categories. Bands A..E per matrix doc.
public enum StoryCategory
{
    T1  = 1,   // News short-form (band A)
    T2  = 2,   // Devotional reel (band A)
    T3  = 3,   // Motivational reel (band A)
    T4  = 4,   // Long-form storytelling (band B)
    T5  = 5,   // Podcast visualiser (band B)
    T6  = 6,   // Historical documentary (band B)
    T7  = 7,   // Krishna-Arjuna mythology (band C)                      // FORBIDDEN-LITERAL-ALLOWED: enum-member comment describing what story category T7 stands for in the closed StoryCategory enum.
    T8  = 8,   // Kids runtime cinema (band C)
    T9  = 9,   // Explainer (band C)
    T10 = 10,  // Filler cinematic (band D)
    T11 = 11,  // B-roll cinematic (band D)
    T12 = 12,  // Dream / hallucination (band D)
    T13 = 13,  // Hero-shot realism (band E)
}

// 17 nativity lanes (PENDING-LOCK per 03_OUTPUT_MATRIX.md §3).
// Order locked: Telugu, Hindi, Tamil, Kannada, Malayalam,
// Marathi, Bengali, Gujarati, Punjabi, Odia, Assamese,
// English-IN, Sanskrit, Urdu, Bhojpuri, Sinhala, Nepali.
public enum NativityLane
{
    N1  = 1,   // Telugu
    N2  = 2,   // Hindi
    N3  = 3,   // Tamil
    N4  = 4,   // Kannada
    N5  = 5,   // Malayalam
    N6  = 6,   // Marathi
    N7  = 7,   // Bengali
    N8  = 8,   // Gujarati
    N9  = 9,   // Punjabi
    N10 = 10,  // Odia
    N11 = 11,  // Assamese
    N12 = 12,  // English-IN
    N13 = 13,  // Sanskrit
    N14 = 14,  // Urdu
    N15 = 15,  // Bhojpuri
    N16 = 16,  // Sinhala
    N17 = 17,  // Nepali
}

// 31 output formats (F0 + F1..F30). F0 = slideshow fallback
// (explicitly NOT a Cinema OS first-class format - allowed only
// for debug placeholder runs). F1..F30 must satisfy the 8 No-
// Illusion Contract attestations.
public enum OutputFormat
{
    F0  = 0,   // Slideshow fallback (debug only)
    F1  = 1,   // Full 3D Runtime Cinema
    F2  = 2,   // 2.5D Performance Cinema
    F3  = 3,   // Hybrid 3D + 2.5D
    F4  = 4,   // Stylized 2D Runtime (Arcane / anime-cinematic)
    F5  = 5,   // Emotional Dialogue Cinema
    F6  = 6,   // Mythological Runtime
    F7  = 7,   // Atmospheric Story Runtime
    F8  = 8,   // Dream / Consciousness
    F9  = 9,   // Massive Battlefield Runtime
    F10 = 10,  // Intimate Micro-Emotion
    F11 = 11,  // Spiritual / Divine Presence
    F12 = 12,  // Survival / Harsh Nature
    F13 = 13,  // Psychological Fracture
    F14 = 14,  // Hyper-Reality
    F15 = 15,  // Single-Take Living Cinema
    F16 = 16,  // Environmental Consciousness
    F17 = 17,  // Musical Performance Cinema
    F18 = 18,  // Ritual Cinema (mythology critical path)
    F19 = 19,  // Civilization-Scale Runtime
    F20 = 20,  // Cosmic Scale
    F21 = 21,  // Memory Cinema
    F22 = 22,  // Mythic Symbol Cinema
    F23 = 23,  // Living Documentary
    F24 = 24,  // Emotional Horror Runtime
    F25 = 25,  // Child-Imagination Cinema
    F26 = 26,  // Cinematic Meditation Mode
    F27 = 27,  // Emotionally Reactive Action
    F28 = 28,  // Non-Human Perspective
    F29 = 29,  // Reality-Bending Cinematic Physics
    F30 = 30,  // Living Myth Engine Cinema
}

// 8 dimensional render styles. Any OutputFormat can render in
// any DimensionalStyle (interpreter-per-format design).
public enum DimensionalStyle
{
    Dim3dFull          = 1, // dim-3d-full
    Dim25dParallax     = 2, // dim-2.5d-parallax
    Dim3dPlus25d       = 3, // dim-3d-plus-2.5d
    Dim2dFlat          = 4, // dim-2d-flat (NPR)
    DimStereo3dSbs     = 5, // dim-stereo-3d-sbs
    DimVolumetric      = 6, // dim-volumetric (god-rays / mist)
    DimSymbolicMorph   = 7, // dim-symbolic-morph (GN morphs)
    DimCyclesHeroShot  = 8, // dim-cycles-hero (F13/F14 only)
}

// 8 No-Illusion Contract attestations (03_OUTPUT_MATRIX.md §7).
// Every F1..F30 render MUST attest all 8 to pass the contract.
[System.Flags]
public enum PerformanceContractTag
{
    None             = 0,
    Act              = 1 << 0, // rigged acting
    Walk             = 1 << 1, // locomotion / foot-IK
    React            = 1 << 2, // emotional reactivity
    Lipsync          = 1 << 3, // phoneme-driven mouth
    EnvReact         = 1 << 4, // env responds to performance
    CameraIntent     = 1 << 5, // DCA / camera intelligence
    BgmAdaptive      = 1 << 6, // adaptive BGM
    VfxContextual    = 1 << 7, // VFX bound to meaning
    All              = Act | Walk | React | Lipsync
                       | EnvReact | CameraIntent
                       | BgmAdaptive | VfxContextual,
}
