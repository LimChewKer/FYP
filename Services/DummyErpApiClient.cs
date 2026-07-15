using System.Net.Http.Json;
using ErpTranslateNluRagApp.Models;
using ERPVoiceAvatarApp.Services.NLU;

namespace ErpTranslateNluRagApp.Services;

public class DummyErpApiClient
{
    private readonly HttpClient _httpClient;

    public DummyErpApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<DummyErpLookupResult?> LookupAsync(
        string category,
        string translatedText,
        NluResult nlu,
        SmartErpQuery? smartQuery = null)
    {
        var response = await _httpClient.PostAsJsonAsync("/api/dummy-erp/query", new DummyErpQueryRequest
        {
            Category = category,
            TranslatedText = translatedText,
            Nlu = nlu,
            SmartQuery = smartQuery
        });

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DummyErpLookupResult>();
    }

    public async Task<UnifiedAssistantSubmissionResult?> SubmitAsync(UnifiedAssistantForm form)
    {
        var response = await _httpClient.PostAsJsonAsync("/api/dummy-erp/submit", new DummyErpSubmitRequest
        {
            Form = form
        });

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<UnifiedAssistantSubmissionResult>();
    }
}
