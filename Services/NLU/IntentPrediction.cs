using Microsoft.ML.Data;

namespace ERPVoiceAvatarApp.Services.NLU
{
    public class IntentPrediction
    {
        [ColumnName("PredictedLabel")]
        public string PredictedIntent { get; set; } = string.Empty;

        public float[] Score { get; set; } = System.Array.Empty<float>();
    }
}
