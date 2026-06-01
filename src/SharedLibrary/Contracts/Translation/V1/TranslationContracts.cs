namespace SharedLibrary.Models
{
    public class TranslationRequest
    {
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }
        public string Text { get; set; }
    }

    public class TranslatedScript
    {
        public string Language { get; set; }
        public string Script { get; set; }
    }

    public class TranslatedScene
    {
        public string Language { get; set; }
        public string Scene { get; set; }
    }

    public class BulkTranslationResult
    {
        public List<TranslatedScript> Scripts { get; set; }
        public List<TranslatedScene> Scenes { get; set; }
    }

    public static class SupportedLanguages
    {
        public static readonly string[] Languages = new[] { "en", "hi", "es", "fr", "de" };
    }
}
