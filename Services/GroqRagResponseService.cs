using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ErpRagBlazorApp.Rag.Models;

namespace ErpTranslateNluRagApp.Services;

public class GroqRagResponseService
{
    private const string DefaultBaseUrl = "https://api.groq.com/openai/v1/";
    private const string DefaultModel = "llama-3.3-70b-versatile";

    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GroqRagResponseService> _logger;

    public GroqRagResponseService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<GroqRagResponseService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string?> GenerateReplyAsync(
        string userMessage,
        string category,
        string action,
        RagSection section,
        ConversationContext? context = null)
    {
        var apiKey = _configuration["Groq:ApiKey"]
                     ?? _configuration["GROQ_API_KEY"]
                     ?? Environment.GetEnvironmentVariable("GROQ_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return null;
        }

        var baseUrl = _configuration["Groq:BaseUrl"] ?? DefaultBaseUrl;
        var model = _configuration["Groq:Model"] ?? DefaultModel;

        try
        {
            var request = new GroqChatCompletionRequest
            {
                Model = model,
                Temperature = 0.35m,
                Messages =
                [
                    new GroqMessage
                    {
                        Role = "system",
                        Content =
                            "You are an ERP assistant. Answer using only the provided ERP guide context. " +
                            "Be helpful, natural, and concise. Explain what the user should do in ERP, " +
                            "summarize the exact path or steps when available, and end with 1 or 2 short next suggestions. " +
                            "Do not mention forms, form fields, payloads, API submissions, or a form below. " +
                            "If the guide context is not enough, say that clearly and do not invent ERP behavior."
                    },
                    new GroqMessage
                    {
                        Role = "user",
                        Content = BuildPrompt(userMessage, category, action, section, context)
                    }
                ]
            };

            using var response = await PostChatCompletionAsync(apiKey, baseUrl, request);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Groq RAG request failed with status {StatusCode}: {Error}", response.StatusCode, error);
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<GroqChatCompletionResponse>();
            return payload?.Choices?
                .Select(choice => choice.Message?.Content?.Trim())
                .FirstOrDefault(content => !string.IsNullOrWhiteSpace(content));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Groq RAG request failed unexpectedly.");
            return null;
        }
    }

    public async Task<string?> GenerateGeneralReplyAsync(
        string userMessage,
        string translatedMessage,
        string detectedLanguage,
        ConversationContext? context = null)
    {
        var apiKey = _configuration["Groq:ApiKey"]
                     ?? _configuration["GROQ_API_KEY"]
                     ?? Environment.GetEnvironmentVariable("GROQ_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return null;
        }

        var baseUrl = _configuration["Groq:BaseUrl"] ?? DefaultBaseUrl;
        var model = _configuration["Groq:Model"] ?? DefaultModel;

        try
        {
            var request = new GroqChatCompletionRequest
            {
                Model = model,
                Temperature = 0.55m,
                Messages =
                [
                    new GroqMessage
                    {
                        Role = "system",
                        Content =
                            "You are WinCom ERP Chatbot. For normal chat, answer naturally and concisely. " +
                            "Do not invent ERP database results, PDF source links, or ERP form submissions. " +
                            "If the user asks for ERP records, ERP steps, reports, invoices, orders, inventory, or employees, " +
                            "briefly ask them to send the ERP request clearly so the ERP tools can handle it."
                    },
                    new GroqMessage
                    {
                        Role = "user",
                        Content =
                            $"Original user message: {userMessage}\n" +
                            $"Detected language: {detectedLanguage}\n" +
                            $"English translation: {translatedMessage}\n" +
                            $"Current ERP category context: {context?.CurrentCategory ?? "none"}\n" +
                            $"Current ERP action context: {context?.CurrentAction ?? "none"}\n\n" +
                            "Reply to the user in English in 1 to 4 short sentences."
                    }
                ]
            };

            using var response = await PostChatCompletionAsync(apiKey, baseUrl, request);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Groq general chat request failed with status {StatusCode}: {Error}", response.StatusCode, error);
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<GroqChatCompletionResponse>();
            return payload?.Choices?
                .Select(choice => choice.Message?.Content?.Trim())
                .FirstOrDefault(content => !string.IsNullOrWhiteSpace(content));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Groq general chat request failed unexpectedly.");
            return null;
        }
    }

    public async Task<GroqRouteDecision?> AnalyzeRouteAsync(
        string translatedMessage,
        string availableCapabilities,
        ConversationContext? context = null)
    {
        var apiKey = _configuration["Groq:ApiKey"]
                     ?? _configuration["GROQ_API_KEY"]
                     ?? Environment.GetEnvironmentVariable("GROQ_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return null;
        }

        var baseUrl = _configuration["Groq:BaseUrl"] ?? DefaultBaseUrl;
        var model = _configuration["Groq:Model"] ?? DefaultModel;

        try
        {
            var request = new GroqChatCompletionRequest
            {
                Model = model,
                Temperature = 0.1m,
                Messages =
                [
                    new GroqMessage
                    {
                        Role = "system",
                        Content =
                            "You classify ERP chatbot messages. Return only valid JSON, no markdown. " +
                            "route must be one of: general, capability, erp. " +
                            "Use capability when the user asks what the bot can check/create/edit/delete/help with, " +
                            "what actions are supported, or what ERP things are available. " +
                            "Use erp when the user asks for a real ERP lookup, report, database action, form action, or PDF guide steps. " +
                            "Use general for casual or non-ERP chat. " +
                            "category may be Orders, Invoices, Inventory, Employees, or null. " +
                            "action may be Check, Create, Edit, Delete, Help, or null."
                    },
                    new GroqMessage
                    {
                        Role = "user",
                        Content =
                            $"Message: {translatedMessage}\n" +
                            $"Current category context: {context?.CurrentCategory ?? "none"}\n" +
                            $"Current action context: {context?.CurrentAction ?? "none"}\n\n" +
                            $"Available ERP capabilities:\n{availableCapabilities}\n\n" +
                            "JSON shape: {\"route\":\"capability|erp|general\",\"category\":null,\"action\":null,\"reason\":\"short\"}"
                    }
                ]
            };

            using var response = await PostChatCompletionAsync(apiKey, baseUrl, request);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Groq route request failed with status {StatusCode}: {Error}", response.StatusCode, error);
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<GroqChatCompletionResponse>();
            var content = payload?.Choices?
                .Select(choice => choice.Message?.Content?.Trim())
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

            return ParseRouteDecision(content);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Groq route request failed unexpectedly.");
            return null;
        }
    }

    public async Task<string?> GenerateCapabilityReplyAsync(
        string translatedMessage,
        string availableCapabilities,
        string? requestedAction,
        ConversationContext? context = null)
    {
        var apiKey = _configuration["Groq:ApiKey"]
                     ?? _configuration["GROQ_API_KEY"]
                     ?? Environment.GetEnvironmentVariable("GROQ_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return null;
        }

        var baseUrl = _configuration["Groq:BaseUrl"] ?? DefaultBaseUrl;
        var model = _configuration["Groq:Model"] ?? DefaultModel;

        try
        {
            var request = new GroqChatCompletionRequest
            {
                Model = model,
                Temperature = 0.35m,
                Messages =
                [
                    new GroqMessage
                    {
                        Role = "system",
                        Content =
                            "You explain what this ERP chatbot can do. Use only the provided capabilities. " +
                            "Be natural and concise. Do not claim completed database results. " +
                            "Give examples the user can type. If the user asks about one action, focus on that action."
                    },
                    new GroqMessage
                    {
                        Role = "user",
                        Content =
                            $"User capability question: {translatedMessage}\n" +
                            $"Detected requested action: {requestedAction ?? "none"}\n" +
                            $"Current category context: {context?.CurrentCategory ?? "none"}\n\n" +
                            $"Available ERP capabilities:\n{availableCapabilities}\n\n" +
                            "Write the answer in plain text."
                    }
                ]
            };

            using var response = await PostChatCompletionAsync(apiKey, baseUrl, request);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Groq capability request failed with status {StatusCode}: {Error}", response.StatusCode, error);
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<GroqChatCompletionResponse>();
            return payload?.Choices?
                .Select(choice => choice.Message?.Content?.Trim())
                .FirstOrDefault(content => !string.IsNullOrWhiteSpace(content));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Groq capability request failed unexpectedly.");
            return null;
        }
    }

    private static GroqRouteDecision? ParseRouteDecision(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var json = ExtractJsonObject(content);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<GroqRouteDecision>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<HttpResponseMessage> PostChatCompletionAsync(
        string apiKey,
        string baseUrl,
        GroqChatCompletionRequest request)
    {
        var endpoint = new Uri(new Uri(baseUrl), "chat/completions");
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        return await _httpClient.SendAsync(httpRequest);
    }

    private static string? ExtractJsonObject(string content)
    {
        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        return start >= 0 && end > start
            ? content[start..(end + 1)]
            : null;
    }

    private static string BuildPrompt(
        string userMessage,
        string category,
        string action,
        RagSection section,
        ConversationContext? context)
    {
        var steps = section.Steps.Any()
            ? string.Join("\n", section.Steps.Select((step, index) => $"{index + 1}. {step}"))
            : "No explicit steps provided.";

        return
            $"User request: {userMessage}\n" +
            $"Detected category: {category}\n" +
            $"Detected action: {action}\n" +
            $"Conversation category context: {context?.CurrentCategory ?? "none"}\n" +
            $"Conversation action context: {context?.CurrentAction ?? "none"}\n\n" +
            "ERP guide context:\n" +
            $"Module: {section.Title}\n" +
            $"Path: {section.Path}\n" +
            $"Purpose: {section.Purpose}\n" +
            $"Steps:\n{steps}\n\n" +
            "Write a user-facing ERP answer in plain text. " +
            "Include the ERP path when helpful. " +
            "Do not mention any form, dynamic form, submission payload, or form below.";
    }

    private sealed class GroqChatCompletionRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = DefaultModel;

        [JsonPropertyName("messages")]
        public List<GroqMessage> Messages { get; set; } = new();

        [JsonPropertyName("temperature")]
        public decimal Temperature { get; set; }
    }

    private sealed class GroqMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }

    private sealed class GroqChatCompletionResponse
    {
        [JsonPropertyName("choices")]
        public List<GroqChoice>? Choices { get; set; }
    }

    private sealed class GroqChoice
    {
        [JsonPropertyName("message")]
        public GroqMessage? Message { get; set; }
    }
}

public class GroqRouteDecision
{
    [JsonPropertyName("route")]
    public string? Route { get; set; }

    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("action")]
    public string? Action { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }
}
