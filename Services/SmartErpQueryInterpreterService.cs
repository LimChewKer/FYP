using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ErpTranslateNluRagApp.Models;

namespace ErpTranslateNluRagApp.Services;

public class SmartErpQueryInterpreterService
{
    private const string DefaultBaseUrl = "https://api.groq.com/openai/v1/";
    private const string DefaultModel = "llama-3.3-70b-versatile";

    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmartErpQueryInterpreterService> _logger;

    public SmartErpQueryInterpreterService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<SmartErpQueryInterpreterService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<SmartErpQuery> InterpretAsync(string translatedText, ConversationContext? context = null)
    {
        var fallback = BuildFallback(translatedText, context);
        var apiKey = _configuration["Groq:ApiKey"]
                     ?? _configuration["GROQ_API_KEY"]
                     ?? Environment.GetEnvironmentVariable("GROQ_API_KEY");

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return fallback;
        }

        try
        {
            var baseUrl = _configuration["Groq:BaseUrl"] ?? DefaultBaseUrl;

            var request = new InterpreterChatCompletionRequest
            {
                Model = _configuration["Groq:Model"] ?? DefaultModel,
                Temperature = 0.1m,
                Messages =
                [
                    new InterpreterMessage
                    {
                        Role = "system",
                        Content =
                            "You extract ERP query meaning. Return JSON only with keys: " +
                            "suggestedCategory, suggestedAction, queryMode, reportType, dateFrom, dateTo, " +
                            "startLetter, endLetter, excludedLetters, excludedMonths, minAmount, maxAmount, " +
                            "customerStartsWith, status, searchText. " +
                            "Categories allowed: Orders, Invoices, Inventory, Employees. " +
                            "Actions allowed: Check, Create, Edit, Delete, Help. " +
                            "queryMode allowed: lookup, report, list. " +
                            "If the user asks for sales report, prefer category Invoices and action Check. " +
                            "If the user excludes a month, put the month number in excludedMonths, for example March is 03. " +
                            "If the user asks over RM1000, set minAmount to 1000. " +
                            "If customer starts with A, set customerStartsWith to A. " +
                            "If status unpaid, set status to Unpaid. " +
                            "If the user asks for employee names or staff names, prefer category Employees and action Check. " +
                            "Use ISO date format YYYY-MM-DD when you can infer a date range."
                    },
                    new InterpreterMessage
                    {
                        Role = "user",
                        Content = BuildPrompt(translatedText, context)
                    }
                ]
            };

            using var response = await PostChatCompletionAsync(apiKey, baseUrl, request);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Smart query interpretation failed with status {StatusCode}.", response.StatusCode);
                return fallback;
            }

            var payload = await response.Content.ReadFromJsonAsync<InterpreterChatCompletionResponse>();
            var content = payload?.Choices?
                .Select(choice => choice.Message?.Content?.Trim())
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

            if (string.IsNullOrWhiteSpace(content))
            {
                return fallback;
            }

            var parsed = ParseJson(content);
            var merged = Merge(fallback, parsed);
            return StabilizeDeterministicSignals(translatedText, merged, context);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Smart query interpretation failed unexpectedly.");
            return fallback;
        }
    }

    private static SmartErpQuery BuildFallback(string translatedText, ConversationContext? context)
    {
        var lower = translatedText.ToLowerInvariant();
        var result = new SmartErpQuery
        {
            SuggestedCategory = DetectCategoryFallback(lower, context),
            SuggestedAction = DetectActionFallback(lower, context),
            QueryMode = lower.Contains("report", StringComparison.OrdinalIgnoreCase) ? "report" : "lookup",
            ReportType = lower.Contains("sales report", StringComparison.OrdinalIgnoreCase) ? "sales_report" : null,
            SearchText = translatedText
        };

        ApplyMonthRangeFallback(translatedText, result);
        ApplyLetterRangeFallback(translatedText, result);
        ApplyInvoiceFilterFallback(translatedText, result);

        return result;
    }

    private async Task<HttpResponseMessage> PostChatCompletionAsync(
        string apiKey,
        string baseUrl,
        InterpreterChatCompletionRequest request)
    {
        var endpoint = new Uri(new Uri(baseUrl), "chat/completions");
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        return await _httpClient.SendAsync(httpRequest);
    }

    private static SmartErpQuery StabilizeDeterministicSignals(
        string translatedText,
        SmartErpQuery query,
        ConversationContext? context)
    {
        var stabilized = NormalizeQuery(query);
        var lower = translatedText.ToLowerInvariant();

        if (lower.Contains("sales report", StringComparison.OrdinalIgnoreCase))
        {
            stabilized.SuggestedCategory = "Invoices";
            stabilized.SuggestedAction = "Check";
            stabilized.QueryMode = "report";
            stabilized.ReportType = "sales_report";
        }

        if (lower.Contains("employee", StringComparison.OrdinalIgnoreCase) ||
            lower.Contains("employees", StringComparison.OrdinalIgnoreCase) ||
            lower.Contains("staff", StringComparison.OrdinalIgnoreCase))
        {
            stabilized.SuggestedCategory ??= "Employees";
            stabilized.SuggestedAction ??= "Check";
        }

        var deterministic = BuildFallback(translatedText, context);
        if (!string.IsNullOrWhiteSpace(deterministic.DateFrom) || !string.IsNullOrWhiteSpace(deterministic.DateTo))
        {
            stabilized.DateFrom = deterministic.DateFrom;
            stabilized.DateTo = deterministic.DateTo;
        }

        if (!string.IsNullOrWhiteSpace(deterministic.StartLetter) || !string.IsNullOrWhiteSpace(deterministic.EndLetter))
        {
            stabilized.StartLetter = deterministic.StartLetter;
            stabilized.EndLetter = deterministic.EndLetter;
            stabilized.ExcludedLetters = deterministic.ExcludedLetters;
        }

        if (deterministic.ExcludedMonths.Count > 0)
        {
            stabilized.ExcludedMonths = deterministic.ExcludedMonths;
        }

        stabilized.MinAmount = deterministic.MinAmount ?? stabilized.MinAmount;
        stabilized.MaxAmount = deterministic.MaxAmount ?? stabilized.MaxAmount;
        stabilized.CustomerStartsWith = deterministic.CustomerStartsWith ?? stabilized.CustomerStartsWith;
        stabilized.Status = deterministic.Status ?? stabilized.Status;

        return stabilized;
    }

    private static string BuildPrompt(string translatedText, ConversationContext? context)
    {
        return
            $"User query: {translatedText}\n" +
            $"Current category context: {context?.CurrentCategory ?? "none"}\n" +
            $"Current action context: {context?.CurrentAction ?? "none"}\n" +
            "Extract the ERP meaning and return only valid JSON.";
    }

    private static SmartErpQuery ParseJson(string content)
    {
        var json = ExtractJsonObject(content);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SmartErpQuery();
        }

        var parsed = JsonSerializer.Deserialize<SmartErpQuery>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return NormalizeQuery(parsed);
    }

    private static string? ExtractJsonObject(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        content = content.Trim();
        if (content.StartsWith("```", StringComparison.Ordinal))
        {
            content = Regex.Replace(content, @"^```(?:json)?\s*|\s*```$", string.Empty, RegexOptions.IgnoreCase);
        }

        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        return content[start..(end + 1)];
    }

    private static SmartErpQuery Merge(SmartErpQuery fallback, SmartErpQuery parsed)
    {
        fallback = NormalizeQuery(fallback);
        parsed = NormalizeQuery(parsed);

        return new SmartErpQuery
        {
            SuggestedCategory = FirstNonBlank(parsed.SuggestedCategory, fallback.SuggestedCategory),
            SuggestedAction = FirstNonBlank(parsed.SuggestedAction, fallback.SuggestedAction),
            QueryMode = FirstNonBlank(parsed.QueryMode, fallback.QueryMode),
            ReportType = FirstNonBlank(parsed.ReportType, fallback.ReportType),
            DateFrom = FirstNonBlank(parsed.DateFrom, fallback.DateFrom),
            DateTo = FirstNonBlank(parsed.DateTo, fallback.DateTo),
            StartLetter = FirstNonBlank(parsed.StartLetter, fallback.StartLetter),
            EndLetter = FirstNonBlank(parsed.EndLetter, fallback.EndLetter),
            ExcludedLetters = parsed.ExcludedLetters.Count > 0 ? parsed.ExcludedLetters : fallback.ExcludedLetters,
            ExcludedMonths = parsed.ExcludedMonths.Count > 0 ? parsed.ExcludedMonths : fallback.ExcludedMonths,
            MinAmount = parsed.MinAmount ?? fallback.MinAmount,
            MaxAmount = parsed.MaxAmount ?? fallback.MaxAmount,
            CustomerStartsWith = FirstNonBlank(parsed.CustomerStartsWith, fallback.CustomerStartsWith),
            Status = FirstNonBlank(parsed.Status, fallback.Status),
            SearchText = FirstNonBlank(parsed.SearchText, fallback.SearchText)
        };
    }

    private static SmartErpQuery NormalizeQuery(SmartErpQuery? query)
    {
        query ??= new SmartErpQuery();

        return new SmartErpQuery
        {
            SuggestedCategory = NormalizeText(query.SuggestedCategory),
            SuggestedAction = NormalizeText(query.SuggestedAction),
            QueryMode = NormalizeText(query.QueryMode),
            ReportType = NormalizeText(query.ReportType),
            DateFrom = NormalizeText(query.DateFrom),
            DateTo = NormalizeText(query.DateTo),
            StartLetter = NormalizeSingleLetter(query.StartLetter),
            EndLetter = NormalizeSingleLetter(query.EndLetter),
            ExcludedLetters = (query.ExcludedLetters ?? [])
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => NormalizeSingleLetter(value))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Cast<string>()
                .ToList(),
            ExcludedMonths = (query.ExcludedMonths ?? [])
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(NormalizeMonthValue)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Cast<string>()
                .ToList(),
            MinAmount = query.MinAmount,
            MaxAmount = query.MaxAmount,
            CustomerStartsWith = NormalizeSingleLetter(query.CustomerStartsWith),
            Status = NormalizeText(query.Status),
            SearchText = NormalizeText(query.SearchText)
        };
    }

    private static string? NormalizeText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? NormalizeSingleLetter(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var letter = value.Trim().FirstOrDefault(char.IsLetter);
        return letter == default ? null : char.ToUpperInvariant(letter).ToString();
    }

    private static string? FirstNonBlank(params string?[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    }

    private static string? DetectCategoryFallback(string lower, ConversationContext? context)
    {
        if (lower.Contains("employee", StringComparison.Ordinal) || lower.Contains("staff", StringComparison.Ordinal))
        {
            return "Employees";
        }

        if (lower.Contains("invoice", StringComparison.Ordinal) ||
            lower.Contains("billing", StringComparison.Ordinal) ||
            lower.Contains("payment", StringComparison.Ordinal) ||
            lower.Contains("sales report", StringComparison.Ordinal) ||
            lower.Contains("revenue", StringComparison.Ordinal))
        {
            return "Invoices";
        }

        if (lower.Contains("inventory", StringComparison.Ordinal) ||
            lower.Contains("stock", StringComparison.Ordinal) ||
            lower.Contains("warehouse", StringComparison.Ordinal) ||
            lower.Contains("product", StringComparison.Ordinal))
        {
            return "Inventory";
        }

        if (lower.Contains("order", StringComparison.Ordinal) ||
            lower.Contains("delivery request", StringComparison.Ordinal) ||
            lower.Contains("customer po", StringComparison.Ordinal))
        {
            return "Orders";
        }

        return context?.CurrentCategory;
    }

    private static string? DetectActionFallback(string lower, ConversationContext? context)
    {
        if (ContainsActionTerm(lower, "delete", "remove"))
        {
            return "Delete";
        }

        if (ContainsActionTerm(lower, "edit", "update"))
        {
            return "Edit";
        }

        if (ContainsActionTerm(lower, "create", "new"))
        {
            return "Create";
        }

        if (ContainsActionTerm(lower, "how", "steps", "help"))
        {
            return "Help";
        }

        if (ContainsActionTerm(lower, "show", "report", "list", "find", "check"))
        {
            return "Check";
        }

        return context?.CurrentAction;
    }

    private static bool ContainsActionTerm(string lower, params string[] terms)
    {
        return terms.Any(term =>
            term.Contains(' ', StringComparison.Ordinal)
                ? lower.Contains(term, StringComparison.Ordinal)
                : Regex.IsMatch(
                    lower,
                    $@"(?<![a-z0-9]){Regex.Escape(term)}(?![a-z0-9])",
                    RegexOptions.IgnoreCase));
    }

    private static void ApplyMonthRangeFallback(string translatedText, SmartErpQuery query)
    {
        var match = Regex.Match(
            translatedText,
            @"\b(?:between|from)\s+([A-Za-z]+)\s+(?:to|and)\s+([A-Za-z]+)\b",
            RegexOptions.IgnoreCase);

        if (match.Success)
        {
            var year = DateTime.UtcNow.Year;
            if (TryBuildMonthDate(match.Groups[1].Value, year, true, out var dateFrom))
            {
                query.DateFrom = dateFrom;
            }

            if (TryBuildMonthDate(match.Groups[2].Value, year, false, out var dateTo))
            {
                query.DateTo = dateTo;
            }
        }

        var excluded = Regex.Match(
            translatedText,
            @"\b(?:without|exclude|excluding)\s+([A-Za-z]+(?:\s*(?:,|and)\s*[A-Za-z]+)*)\b",
            RegexOptions.IgnoreCase);
        if (excluded.Success)
        {
            query.ExcludedMonths = Regex.Matches(excluded.Groups[1].Value, "[A-Za-z]+")
                .Select(token => NormalizeMonthValue(token.Value))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Cast<string>()
                .ToList();
        }
    }

    private static void ApplyInvoiceFilterFallback(string translatedText, SmartErpQuery query)
    {
        var amountAbove = Regex.Match(
            translatedText,
            @"\b(?:over|above|greater\s+than|more\s+than|>=)\s*(?:rm|myr|\$)?\s*([0-9]+(?:\.[0-9]+)?)\b",
            RegexOptions.IgnoreCase);
        if (amountAbove.Success &&
            decimal.TryParse(amountAbove.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var minAmount))
        {
            query.MinAmount = minAmount;
        }

        var amountBelow = Regex.Match(
            translatedText,
            @"\b(?:under|below|less\s+than|<=)\s*(?:rm|myr|\$)?\s*([0-9]+(?:\.[0-9]+)?)\b",
            RegexOptions.IgnoreCase);
        if (amountBelow.Success &&
            decimal.TryParse(amountBelow.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var maxAmount))
        {
            query.MaxAmount = maxAmount;
        }

        var customerStarts = Regex.Match(
            translatedText,
            @"\bcustomer(?:\s+name)?\s+starts?\s+with\s+([A-Za-z])\b",
            RegexOptions.IgnoreCase);
        if (customerStarts.Success)
        {
            query.CustomerStartsWith = customerStarts.Groups[1].Value.ToUpperInvariant();
        }

        var status = Regex.Match(
            translatedText,
            @"\bstatus\s+(unpaid|paid|posted|draft|open|pending(?:\s+payment)?)\b|\b(unpaid|paid)\b",
            RegexOptions.IgnoreCase);
        if (status.Success)
        {
            query.Status = NormalizeStatus(status.Groups[1].Success ? status.Groups[1].Value : status.Groups[2].Value);
        }
    }

    private static void ApplyLetterRangeFallback(string translatedText, SmartErpQuery query)
    {
        var match = Regex.Match(
            translatedText,
            @"\bstarting\s+from\s+([a-z])\s+(?:to|-)\s+([a-z])(?:\s+without\s+([a-z](?:\s*(?:,|and)\s*[a-z])*))?",
            RegexOptions.IgnoreCase);

        if (!match.Success)
        {
            return;
        }

        query.StartLetter = match.Groups[1].Value.ToUpperInvariant();
        query.EndLetter = match.Groups[2].Value.ToUpperInvariant();

        if (!string.IsNullOrWhiteSpace(match.Groups[3].Value))
        {
            query.ExcludedLetters = Regex.Matches(match.Groups[3].Value, "[A-Za-z]")
                .Select(token => token.Value.ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    private static bool TryBuildMonthDate(string monthToken, int year, bool firstDay, out string date)
    {
        date = string.Empty;
        var month = monthToken[..Math.Min(3, monthToken.Length)].ToLowerInvariant();
        var monthNumber = month switch
        {
            "jan" => 1,
            "feb" => 2,
            "mar" => 3,
            "apr" => 4,
            "may" => 5,
            "jun" => 6,
            "jul" => 7,
            "aug" => 8,
            "sep" => 9,
            "oct" => 10,
            "nov" => 11,
            "dec" => 12,
            _ => 0
        };

        if (monthNumber == 0)
        {
            return false;
        }

        var day = firstDay ? 1 : DateTime.DaysInMonth(year, monthNumber);
        date = new DateTime(year, monthNumber, day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return true;
    }

    private static string? NormalizeMonthValue(string? monthToken)
    {
        if (string.IsNullOrWhiteSpace(monthToken))
        {
            return null;
        }

        var token = monthToken.Trim();
        if (int.TryParse(token, CultureInfo.InvariantCulture, out var numericMonth) &&
            numericMonth is >= 1 and <= 12)
        {
            return numericMonth.ToString("00", CultureInfo.InvariantCulture);
        }

        if (DateTime.TryParseExact(
                token[..Math.Min(3, token.Length)],
                "MMM",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var namedMonth))
        {
            return namedMonth.Month.ToString("00", CultureInfo.InvariantCulture);
        }

        return null;
    }

    private static string? NormalizeStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        var normalized = status.Trim().ToLowerInvariant();
        return normalized switch
        {
            "paid" => "Posted",
            "posted" => "Posted",
            "unpaid" => "Unpaid",
            "pending" => "Pending Payment",
            "pending payment" => "Pending Payment",
            "draft" => "Draft",
            "open" => "Open",
            _ => status.Trim()
        };
    }

    private sealed class InterpreterChatCompletionRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = DefaultModel;

        [JsonPropertyName("messages")]
        public List<InterpreterMessage> Messages { get; set; } = new();

        [JsonPropertyName("temperature")]
        public decimal Temperature { get; set; }
    }

    private sealed class InterpreterMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }

    private sealed class InterpreterChatCompletionResponse
    {
        [JsonPropertyName("choices")]
        public List<InterpreterChoice>? Choices { get; set; }
    }

    private sealed class InterpreterChoice
    {
        [JsonPropertyName("message")]
        public InterpreterMessage? Message { get; set; }
    }
}
