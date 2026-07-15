using Microsoft.ML;
using ERPTranslationDemo.Services; // only if needed
using System.IO;
using System.Linq;


public class NluMlNetService
{
    private readonly PredictionEngine<IntentData, IntentPrediction> _engine;

    public NluMlNetService()
    {
        var ml = new MLContext();

        using var fs = File.OpenRead(Path.Combine("NLUModel", "nluModel.zip"));
        var model = ml.Model.Load(fs, out _);

        _engine = ml.Model.CreatePredictionEngine<IntentData, IntentPrediction>(model);
    }

    public NluVerifyResult Verify(string translatedText)
    {
        var pred = _engine.Predict(new IntentData { Text = translatedText });

        return new NluVerifyResult
        {
            TranslatedText = translatedText,
            Intent = pred.PredictedLabel,
            Confidence = pred.Score.Length > 0 ? pred.Score.Max() : 0
        };
    }
}
