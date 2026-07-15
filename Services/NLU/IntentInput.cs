using Microsoft.ML.Data;

namespace ERPVoiceAvatarApp.Services.NLU
{
    public class IntentInput
    {
        public string Text { get; set; } = string.Empty;

        // Added so the runtime input schema contains the 'Intent' column
        // (some saved model pipelines reference it during prediction).
        [ColumnName("Intent")]
        public string Intent { get; set; } = string.Empty;
    }
}