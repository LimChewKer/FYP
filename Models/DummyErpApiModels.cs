using ERPVoiceAvatarApp.Services.NLU;
using ErpTranslateNluRagApp.Services;

namespace ErpTranslateNluRagApp.Models;

public class DummyErpQueryRequest
{
    public string Category { get; set; } = string.Empty;
    public string TranslatedText { get; set; } = string.Empty;
    public NluResult Nlu { get; set; } = new();
    public SmartErpQuery? SmartQuery { get; set; }
}

public class DummyErpSubmitRequest
{
    public UnifiedAssistantForm Form { get; set; } = new();
}

public class SmartErpQuery
{
    public string? SuggestedCategory { get; set; }
    public string? SuggestedAction { get; set; }
    public string? QueryMode { get; set; }
    public string? ReportType { get; set; }
    public string? DateFrom { get; set; }
    public string? DateTo { get; set; }
    public string? StartLetter { get; set; }
    public string? EndLetter { get; set; }
    public List<string> ExcludedLetters { get; set; } = new();
    public List<string> ExcludedMonths { get; set; } = new();
    public decimal? MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
    public string? CustomerStartsWith { get; set; }
    public string? Status { get; set; }
    public string? SearchText { get; set; }
}
