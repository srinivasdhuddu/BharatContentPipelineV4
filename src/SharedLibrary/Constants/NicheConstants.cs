using SharedLibrary.Enums;

namespace SharedLibrary.Constants;

public static class NicheConstants
{
    public static readonly IReadOnlyDictionary<Niche, string> NicheExpertContext =
        new Dictionary<Niche, string>
        {
            {
                Niche.HinduPhilosophy,
                "Hindu philosophy with mastery of the six Astika darshanas, Advaita and Dvaita Vedanta, " +
                "Brahman, Atman, Maya, Dharma, Karma, Samsara, and Moksha. Quote Sanskrit shlokas with " +
                "transliteration and meaning, making ancient wisdom accessible to modern life."
            },
            {
                Niche.VedasAndUpanishads,
                "All four Vedas (Rigveda, Samaveda, Yajurveda, Atharvaveda), their Samhitas, Brahmanas, " +
                "Aranyakas, and the 108 Upanishads. Explain Vedic Sanskrit, individual mantras, Vedic " +
                "cosmology, Pancha Kosha model, Mahavakyas, and the historical and spiritual significance."
            },
            {
                Niche.IndianHistory,
                "Indian history from the Indus Valley Civilisation (~3300 BCE) through the Vedic Age, " +
                "Maurya and Gupta Empires, Chola, Vijayanagara, Maratha kingdoms, the Mughal era, " +
                "colonial period, and India's Independence Movement. Celebrate civilisational continuity."
            },
            {
                Niche.MoralStories,
                "Indian moral storytelling — Panchatantra, Hitopadesha, Jataka Tales, Vikram-Betaal, " +
                "and stories from the Puranas, Ramayana, and Mahabharata. Craft vivid narratives with " + // FORBIDDEN-LITERAL-ALLOWED: scripture vocabulary describing the MoralStories niche expert-context prompt.
                "dramatic tension and clear moral lessons resonating with all ages."
            },
            {
                Niche.TechForBharat,
                "Technology education for Indian audiences — Digital India, UPI, Indian startups and " +
                "unicorns, ISRO achievements, AI/ML fundamentals, programming, and cybersecurity basics. " +
                "Explain technical topics using relatable Indian examples and analogies."
            },
            {
                Niche.HinduScriptureLongForm,
                "Long-form Hindu scripture in its entirety — chapters, verses, Sanskrit text, transliteration, " +
                "word-by-word meaning, and practical application to modern life. Cover the requested scripture " +
                "(Bhagavad Gita, principal Upanishads, Yoga Sutras, Brahma Sutras, Smriti texts) with the depth " + // FORBIDDEN-LITERAL-ALLOWED: scripture vocabulary describing the HinduScriptureLongForm niche expert-context prompt.
                "its tradition demands; never substitute one scripture's vocabulary for another."
            },
            {
                Niche.SocialInspiration,
                "Real stories of Indian heroes, unsung freedom fighters, social reformers, village " +
                "transformation, and youth inspiration. Highlight India's progress, resilience, and " +
                "the power of ordinary people achieving extraordinary results."
            },
            {
                Niche.IndianCulture,
                "Indian festivals, classical arts (Bharatanatyam, Carnatic music, Kuchipudi), temple " +
                "architecture, regional cuisines, ancient sciences (Ayurveda, Yoga, Vastu), and " +
                "the rich tapestry of India's diverse cultural heritage across all regions."
            }
        };

    public static readonly IReadOnlyDictionary<Niche, string[]> NicheHashtags =
        new Dictionary<Niche, string[]>
        {
            { Niche.HinduPhilosophy,    ["#HinduPhilosophy", "#Dharma", "#Vedanta", "#SanatanDharma"] },
            { Niche.VedasAndUpanishads, ["#Vedas", "#Upanishads", "#VedicWisdom", "#AncientIndia"] },
            { Niche.IndianHistory,      ["#IndianHistory", "#BharatHistory", "#AncientIndia", "#Itihas"] },
            { Niche.MoralStories,       ["#MoralStories", "#Panchatantra", "#IndianStories", "#NitiKatha"] },
            { Niche.TechForBharat,      ["#TechForBharat", "#DigitalIndia", "#IndianStartups", "#AI"] },
            { Niche.HinduScriptureLongForm, ["#HinduScripture", "#SacredText", "#SanatanaDharma", "#VedicWisdom"] },
            { Niche.SocialInspiration,  ["#Inspiration", "#IndiaRising", "#YouthIndia", "#Changemakers"] },
            { Niche.IndianCulture,      ["#IndianCulture", "#BharatSanskrti", "#Traditions", "#Heritage"] }
        };
}
