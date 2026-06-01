// Cinema OS Phase X · M.1 (KAN-9) — Canonical 5-minute Krishna/Arjuna script.
//
// THIS FILE IS FROZEN. Any beat edit changes the cognitive bundle hash and
// invalidates every downstream cached render. The script targets the
// Long-Form Mythology Dialogue reference genre (Bhagavad-Gita Ch.2 — the
// chariot-side counsel). Three distinct speakers (Narrator, Arjuna, Krishna)
// satisfy KAN-9 DoD #1; the structure (establish → doubt → counsel → action
// → revelation → close) gives the Director enough variety to exercise all
// five engines and the lip-sync path.
//
// All durations are integer seconds. Sum is exactly 300 sec (5 min).
//
// This is *script content*, not generation input — the LLM step is upstream
// of M.1 and out of scope. Phase X locks the script so the first movie is
// reproducible byte-for-byte (DoD #6).

using SharedLibrary.Director;

namespace SharedLibrary.FirstMovie;

public static class CanonicalScript
{
    public const string ScriptId = "firstmovie_krishna_arjuna_v1";
    public const string Title    = "The Counsel at Kurukshetra";
    public const double TotalDurationSec = 300.0; // 5 minutes

    public static FirstMovieScriptBundle Bundle => new(
        ScriptId: ScriptId,
        Title:    Title,
        Genre:    FirstMovieGenre.LongFormMythologyDialogue,
        TotalDurationSec: TotalDurationSec,
        Speakers: new[] { "narrator", "arjuna", "krishna" },
        Beats:    Beats);

    public static IReadOnlyList<DirectorBeat> Beats => _beats;

    // 30 beats summing to 300 sec. Stable ordering, stable ids, stable text.
    // Order matters — it is part of the canonical hash.
    private static readonly DirectorBeat[] _beats = new DirectorBeat[]
    {
        // ── Act I — Establish (60 sec) ─────────────────────────────────────
        new("b01", "s1", "establishing", "awe",        12, null,       Array.Empty<string>(),     null,
            null, "Two armies face each other across the dust of Kurukshetra at dawn.", "kurukshetra_dawn"),
        new("b02", "s1", "establishing", "epic",        8, null,       Array.Empty<string>(),     null,
            null, "Conch shells split the silence; chariot wheels turn.", "kurukshetra_dawn"),
        new("b03", "s1", "dialogue",     "calm",       10, "narrator", new[]{"narrator"},
            "On the field of dharma, two cousins meet — one as charioteer, one as warrior.", null, null, "kurukshetra_dawn"),
        new("b04", "s1", "establishing", "tense",       8, null,       new[]{"arjuna"},           null,
            null, "Arjuna lowers his bow and looks across at his own kin.", "kurukshetra_dawn"),
        new("b05", "s1", "dialogue",     "doubt",      10, "arjuna",   new[]{"arjuna"},
            "Krishna, my limbs grow heavy. My mouth runs dry.", null, null, "kurukshetra_dawn"),
        new("b06", "s1", "dialogue",     "doubt",      12, "arjuna",   new[]{"arjuna"},
            "How can victory taste sweet when it is bought with the blood of my own kin?", null, null, "kurukshetra_dawn"),

        // ── Act II — The Counsel begins (60 sec) ───────────────────────────
        new("b07", "s2", "dialogue",     "calm",       10, "krishna",  new[]{"krishna","arjuna"},
            "Arjuna, you grieve for those who deserve no grief.", null, null, "chariot_interior"),
        new("b08", "s2", "dialogue",     "devotional",  12, "krishna", new[]{"krishna","arjuna"},
            "The wise grieve neither for the living nor for the dead.", null, null, "chariot_interior"),
        new("b09", "s2", "dialogue",     "doubt",      10, "arjuna",   new[]{"arjuna","krishna"},
            "But the bonds of family — are they nothing?", null, null, "chariot_interior"),
        new("b10", "s2", "dialogue",     "calm",       10, "krishna",  new[]{"krishna","arjuna"},
            "The body is a garment. The self that wears it cannot be cut, burned, or drowned.", null, null, "chariot_interior"),
        new("b11", "s2", "action",       "epic",        8, null,       new[]{"krishna","arjuna"},
            null, "The chariot horses snort; dust rises around them.", null, "chariot_interior"),
        new("b12", "s2", "dialogue",     "devotional", 10, "krishna",  new[]{"krishna","arjuna"},
            "Therefore stand and act — not for fruits, but because action is your nature.", null, null, "chariot_interior"),

        // ── Act III — The teaching deepens (60 sec) ────────────────────────
        new("b13", "s3", "dialogue",     "doubt",      10, "arjuna",   new[]{"arjuna","krishna"},
            "Then how shall I act, Krishna, without being bound by what I do?", null, null, "chariot_interior"),
        new("b14", "s3", "dialogue",     "calm",       12, "krishna",  new[]{"krishna","arjuna"},
            "Do your duty with the mind steadied in yoga, abandoning attachment to results.", null, null, "chariot_interior"),
        new("b15", "s3", "dialogue",     "devotional", 10, "krishna",  new[]{"krishna","arjuna"},
            "Equanimity is yoga. Skill in action is yoga.", null, null, "chariot_interior"),
        new("b16", "s3", "action",       "tense",       8, null,       new[]{"arjuna"},
            null, "Arjuna's grip tightens on the great bow Gandiva.", null, "chariot_interior"),
        new("b17", "s3", "dialogue",     "calm",       10, "krishna",  new[]{"krishna","arjuna"},
            "He who acts surrendering all to me — neither rejoices nor grieves.", null, null, "chariot_interior"),
        new("b18", "s3", "dialogue",     "doubt",      10, "arjuna",   new[]{"arjuna","krishna"},
            "Show me, Krishna. Show me what you truly are.", null, null, "chariot_interior"),

        // ── Act IV — The Cosmic Form (60 sec) ──────────────────────────────
        new("b19", "s4", "revelation",   "awe",        14, null,       new[]{"krishna"},
            null, "Krishna's form unfolds — sun and moon his eyes, time his breath, every world held inside him.", null, "cosmic_form"),
        new("b20", "s4", "dialogue",     "awe",         8, "narrator", new[]{"narrator"},
            "What Arjuna sees, no man has seen before.", null, null, "cosmic_form"),
        new("b21", "s4", "revelation",   "epic",       12, null,       new[]{"krishna"},
            null, "Endless mouths, endless arms, endless eyes; suns within suns.", null, "cosmic_form"),
        new("b22", "s4", "dialogue",     "awe",        10, "arjuna",   new[]{"arjuna"},
            "I see all the gods within your body, lord of the worlds.", null, null, "cosmic_form"),
        new("b23", "s4", "dialogue",     "devotional", 10, "krishna",  new[]{"krishna"},
            "I am time, the destroyer of worlds — already these warriors stand slain.", null, null, "cosmic_form"),
        new("b24", "s4", "revelation",   "epic",        6, null,       new[]{"krishna","arjuna"},
            null, "The cosmic form folds back into the familiar dark-blue shepherd.", null, "chariot_interior"),

        // ── Act V — Resolve and ride out (60 sec) ──────────────────────────
        new("b25", "s5", "dialogue",     "calm",       10, "krishna",  new[]{"krishna","arjuna"},
            "Therefore arise, Arjuna. Take up your bow. Be the instrument.", null, null, "chariot_interior"),
        new("b26", "s5", "dialogue",     "devotional", 10, "arjuna",   new[]{"arjuna","krishna"},
            "My doubt is gone, Krishna. By your grace I see clearly. I will act.", null, null, "chariot_interior"),
        new("b27", "s5", "action",       "epic",       12, null,       new[]{"arjuna"},
            null, "Arjuna lifts Gandiva. The string draws taut. The first arrow nocks.", null, "kurukshetra_dawn"),
        new("b28", "s5", "establishing", "epic",       10, null,       Array.Empty<string>(),     null,
            null, "Both armies surge forward. The earth shakes under hoof and wheel.", "kurukshetra_dawn"),
        new("b29", "s5", "dialogue",     "calm",       10, "narrator", new[]{"narrator"},
            "Where there is Krishna, lord of yoga, and Arjuna, the archer, there is victory, prosperity, and unshakable dharma.", null, null, "kurukshetra_dawn"),
        new("b30", "s5", "transition",   "calm",        8, null,       Array.Empty<string>(),     null,
            null, "The dust settles into gold. Fade.", "kurukshetra_dawn"),
    };
}
