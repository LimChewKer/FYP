using System.Text.Json;
using System.Web;

namespace ERPTranslationDemo.Services;

public class FreeTranslateProxy
{
    private readonly HttpClient _http;

    public FreeTranslateProxy(HttpClient http)
    {
        _http = http;
        _http.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<string> TranslateAsync(string text, string targetLang)
    {
        if (string.IsNullOrWhiteSpace(text))
            return text;

        var url =
            "https://translate.googleapis.com/translate_a/single?client=gtx" +
            "&sl=auto" +
            "&tl=" + HttpUtility.UrlEncode(targetLang) +
            "&dt=t&q=" + HttpUtility.UrlEncode(text);

        var raw = await _http.GetStringAsync(url);

        using var doc = JsonDocument.Parse(raw);
        var segments = doc.RootElement[0];

        var result = "";
        foreach (var seg in segments.EnumerateArray())
            result += seg[0].GetString();

        return result;
    }

    public async Task<string> DetectAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "en";

        var url =
            "https://translate.googleapis.com/translate_a/single?client=gtx" +
            "&sl=auto&tl=en&dt=t&q=" + HttpUtility.UrlEncode(text);

        var raw = await _http.GetStringAsync(url);

        using var doc = JsonDocument.Parse(raw);

        if (doc.RootElement.GetArrayLength() >= 3 &&
            doc.RootElement[2].ValueKind == JsonValueKind.String)
        {
            return doc.RootElement[2].GetString() ?? "en";
        }

        return "en";
    }
}
