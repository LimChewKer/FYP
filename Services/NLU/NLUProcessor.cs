using System.Collections.Generic;

namespace ERPVoiceAvatarApp.Services.NLU;

public class NLUProcessor
{
    private readonly IntentClassifier _classifier;
    private readonly EntityExtractor _extractor;

    public NLUProcessor(IntentClassifier classifier, EntityExtractor extractor)
    {
        _classifier = classifier;
        _extractor = extractor;
    }

    public NluResult Process(string text)
    {
        var (intent, confidence) = _classifier.Predict(text);
        var entities = _extractor.Extract(text);

        return new NluResult
        {
            OriginalText = text ?? string.Empty,
            Intent = intent,
            Confidence = confidence,
            Entities = entities
        };
    }
}

public class NluResult
{
    public string OriginalText { get; set; } = string.Empty;
    public string Intent { get; set; } = string.Empty;
    public float Confidence { get; set; }
    public Dictionary<string, string> Entities { get; set; } = new();
}
