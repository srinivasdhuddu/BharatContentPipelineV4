using System.ComponentModel;

namespace ContentService.Models;

public enum MoodKeyword
{
    [Description("Serene — calm, peaceful, and tranquil; suited to meditation and nature content")]
    Serene,

    [Description("Devotional — deeply reverential and spiritually surrendered; suited to bhakti and prayer content")]
    Devotional,

    [Description("Dramatic — intense, emotionally charged, and high-stakes; suited to historical turning points")]
    Dramatic,

    [Description("Triumphant — victorious and uplifting; suited to stories of achievement and national pride")]
    Triumphant,

    [Description("Mysterious — enigmatic and suspenseful; suited to ancient secrets and unexplained phenomena")]
    Mysterious,

    [Description("Contemplative — reflective and introspective; suited to philosophical and moral discourse")]
    Contemplative,

    [Description("Epic — grand in scale and heroic in tone; suited to mythology and empire narratives")]
    Epic,

    [Description("Gentle — warm, soft, and nurturing; suited to moral stories for children")]
    Gentle,

    [Description("Mystical — otherworldly and transcendent; suited to esoteric Vedic and tantric topics")]
    Mystical,

    [Description("Hopeful — optimistic and forward-looking; suited to tech, progress, and social uplift content")]
    Hopeful,
}
