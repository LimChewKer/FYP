using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.ML;

namespace ERPVoiceAvatarApp.Services.NLU
{
    public class IntentClassifier
    {
        private readonly MLContext _mlContext = new();
        private PredictionEngine<IntentInput, IntentPrediction>? _engine;
        private bool _loaded = false;

        private void LoadModel()
        {
            if (_loaded) return;

            string modelDir = Path.Combine(AppContext.BaseDirectory, "MLModels");
            string modelPath = Path.Combine(modelDir, "nlu_intent_model.zip");

            Debug.WriteLine("=== LOAD MODEL START ===");
            Debug.WriteLine("BASE DIR: " + AppContext.BaseDirectory);
            Debug.WriteLine("MODEL PATH: " + modelPath);
            Debug.WriteLine("MODEL EXISTS? " + File.Exists(modelPath));

            Debug.WriteLine("FILES IN RUNTIME MLModels:");
            if (Directory.Exists(modelDir))
            {
                foreach (var f in Directory.GetFiles(modelDir))
                    Debug.WriteLine(" - " + f);
            }
            else
            {
                Debug.WriteLine("MLModels folder NOT FOUND.");
            }

            if (!File.Exists(modelPath))
            {
                // Provide a clear actionable error so it's obvious what to fix
                throw new FileNotFoundException(
                    $"ML model not found at runtime: '{modelPath}'. " +
                    "Ensure the model file is added to the project and set __Copy to Output Directory__ to __Copy if newer__ (or add a <Content> entry in the .csproj)."
                );
            }

            // Actually load the model
            var model = _mlContext.Model.Load(modelPath, out var schema);

            Debug.WriteLine("=== MODEL INPUT SCHEMA READ FROM ZIP ===");
            foreach (var col in schema)
                Debug.WriteLine($" - {col.Name} : {col.Type}");
            Debug.WriteLine("=========================================");

            // Critical: allow missing label columns during prediction
            _engine = _mlContext.Model.CreatePredictionEngine<IntentInput, IntentPrediction>(
                model,
                ignoreMissingColumns: true
            );

            _loaded = true;
        }

        public (string Intent, float Confidence) Predict(string text)
        {
            LoadModel();

            var input = new IntentInput { Text = text ?? string.Empty };
            var prediction = _engine!.Predict(input);

            float confidence = prediction.Score?.Max() ?? 0f;

            return (prediction.PredictedIntent, confidence);
        }
    }
}
