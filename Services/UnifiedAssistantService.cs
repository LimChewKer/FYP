using ERPTranslationDemo.Services;
using ERPVoiceAvatarApp.Services.NLU;
using ErpRagBlazorApp.Rag.Models;
using ErpRagBlazorApp.Rag.Runtime;
using ErpTranslateNluRagApp.Models;
using ErpTranslateNluRagApp.Services.Schemes;

namespace ErpTranslateNluRagApp.Services;

public class UnifiedAssistantService
{
    private static readonly string[] FollowUpHints =
    [
        "what about", "how about", "then", "next", "and", "also", "that", "it", "one", "this"
    ];

    private static readonly string[] RagIntentHints =
    [
        "how", "help", "steps", "guide", "where", "navigate", "path", "instruction", "instructions",
        "tutorial", "process", "procedure"
    ];

    private static readonly string[] OperationalQueryHints =
    [
        "report", "summary", "total", "between", "without", "starting from", "named starting",
        "filter", "show", "list", "find", "search", "check"
    ];

    private readonly FreeTranslateProxy _translator;
    private readonly NLUProcessor _nluProcessor;
    private readonly RagService _ragService;
    private readonly DummyErpApiClient _dummyErpApiClient;
    private readonly GroqRagResponseService _groqRagResponseService;
    private readonly SmartErpQueryInterpreterService _smartErpQueryInterpreterService;
    private readonly IWebHostEnvironment _environment;

    public UnifiedAssistantService(
        FreeTranslateProxy translator,
        NLUProcessor nluProcessor,
        RagService ragService,
        DummyErpApiClient dummyErpApiClient,
        GroqRagResponseService groqRagResponseService,
        SmartErpQueryInterpreterService smartErpQueryInterpreterService,
        IWebHostEnvironment environment)
    {
        _translator = translator;
        _nluProcessor = nluProcessor;
        _ragService = ragService;
        _dummyErpApiClient = dummyErpApiClient;
        _groqRagResponseService = groqRagResponseService;
        _smartErpQueryInterpreterService = smartErpQueryInterpreterService;
        _environment = environment;
    }

    public UnifiedAssistantResult CreateWelcome()
    {
        return new UnifiedAssistantResult
        {
            Reply =
                "I can guide you through ERP tasks in text.\n\n" +
                "Start by telling me a category: Orders, Invoices, Inventory, or Employees.\n" +
                "Then tell me an action: Check, Create, Edit, Delete, or Help.\n\n" +
                "Examples:\n" +
                "1. Check inventory for PRD200\n" +
                "2. Create sales order\n" +
                "3. Edit invoice INV-1001\n" +
                "4. Delete order SO-1001\n" +
                "5. Show sales report between February and June\n" +
                "6. Show employees starting from C to G without F",
            SuggestedOptions =
            [
                "What can I check?",
                "Check inventory for PRD200",
                "Tell me steps to create invoice"
            ]
        };
    }

    public async Task<UnifiedAssistantResult> ProcessAsync(
        string input,
        ConversationContext? context = null)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return new UnifiedAssistantResult
            {
                Reply = "Please enter a message first.",
                AvatarReaction = "error"
            };
        }

        var detectedLanguage = await _translator.DetectAsync(input);
        var translatedText = await _translator.TranslateAsync(input, "en");
        var lower = translatedText.ToLowerInvariant();
        var nlu = _nluProcessor.Process(translatedText);
        var smartQuery = await _smartErpQueryInterpreterService.InterpretAsync(translatedText, context);
        var followUp = IsFollowUp(lower);
        smartQuery = MergeReportFollowUp(smartQuery, context, lower, followUp);
        var capabilitySummary = BuildCapabilitySummary();
        var routeDecision = await _groqRagResponseService.AnalyzeRouteAsync(
            translatedText,
            capabilitySummary,
            context);

        if (IsCasualGeneralMessage(lower) &&
            !HasErpIdentifier(lower) &&
            !HasExplicitErpTerm(lower) &&
            !HasBusinessDataTerm(lower))
        {
            return await BuildGeneralChatResultAsync(
                input,
                detectedLanguage,
                translatedText,
                context);
        }

        if (IsNonErpGeneralQuestion(lower))
        {
            return await BuildGeneralChatResultAsync(
                input,
                detectedLanguage,
                translatedText,
                context);
        }

        if (IsCapabilityRoute(routeDecision) || (routeDecision is null && IsCapabilityQuestion(lower)))
        {
            return await BuildCapabilityResultAsync(
                input,
                detectedLanguage,
                translatedText,
                lower,
                capabilitySummary,
                routeDecision,
                context);
        }

        var detectedCategory = smartQuery.SuggestedCategory
            ?? NormalizeCategory(routeDecision?.Category)
            ?? DetectCategory(lower);
        var detectedAction = smartQuery.SuggestedAction
            ?? NormalizeAction(routeDecision?.Action)
            ?? DetectAction(lower);

        var category = detectedCategory
            ?? (followUp ? context?.CurrentCategory : null)
            ?? context?.CurrentCategory;

        var action = detectedAction
            ?? (followUp ? context?.CurrentAction : null)
            ?? context?.CurrentAction;

        var isOperationalQuery = IsOperationalQuery(lower, smartQuery);
        var isDataLookupIntent = IsDataLookupIntent(lower, smartQuery, isOperationalQuery);
        var isRagIntent = IsProceduralRagIntent(lower, smartQuery, isOperationalQuery, isDataLookupIntent);

        if (IsGeneralRoute(routeDecision) &&
            !HasErpIdentifier(lower) &&
            !HasExplicitErpTerm(lower) &&
            !isOperationalQuery)
        {
            return await BuildGeneralChatResultAsync(
                input,
                detectedLanguage,
                translatedText,
                context);
        }

        if (!IsErpRequest(lower, detectedCategory, smartQuery, isRagIntent, isOperationalQuery, followUp, context, routeDecision))
        {
            return await BuildGeneralChatResultAsync(
                input,
                detectedLanguage,
                translatedText,
                context);
        }

        if (isRagIntent)
        {
            action = "Help";
        }
        else if ((isOperationalQuery || isDataLookupIntent) && CanForceCheckAction(action))
        {
            action = "Check";
        }

        if (category is null)
        {
            return new UnifiedAssistantResult
            {
                OriginalText = input.Trim(),
                DetectedLanguage = detectedLanguage,
                TranslatedText = translatedText,
                AvatarReaction = "unclear-intent",
                SuggestedOptions = ["Orders", "Invoices", "Inventory", "Employees"],
                Reply =
                    "Which ERP area do you want to work with?\n\n" +
                    "You can say:\n" +
                    "1. Orders\n" +
                    "2. Invoices\n" +
                    "3. Inventory\n" +
                    "4. Employees"
            };
        }

        if (action is null)
        {
            return new UnifiedAssistantResult
            {
                OriginalText = input.Trim(),
                DetectedLanguage = detectedLanguage,
                TranslatedText = translatedText,
                Category = category,
                AvatarReaction = "unclear-intent",
                SuggestedOptions = BuildActionOptions(category),
                Reply =
                    $"I understood the category as {category}.\n\n" +
                    "What do you want to do?\n" +
                    "1. Check\n" +
                    "2. Create\n" +
                    "3. Edit\n" +
                    "4. Delete\n" +
                    "5. Help"
            };
        }

        var scheme = new SchemeResult(category, action);
        var ragMatch = _ragService.Query(BuildRetrievalQuery(translatedText, scheme, context), nlu);
        var useRag = ShouldUseRag(action, lower, smartQuery, ragMatch, isRagIntent);
        var dummyData = action == "Check"
            ? await _dummyErpApiClient.LookupAsync(category, translatedText, nlu, smartQuery)
            : null;
        var reply = await BuildReplyAsync(
            category,
            action,
            translatedText,
            nlu,
            ragMatch.Section,
            useRag,
            dummyData,
            context);

        return new UnifiedAssistantResult
        {
            OriginalText = input.Trim(),
            DetectedLanguage = detectedLanguage,
            TranslatedText = translatedText,
            Category = category,
            Action = action,
            Nlu = nlu,
            Section = ragMatch.Section,
            RagScore = ragMatch.Score,
            SourcePdfName = useRag ? ResolveSourcePdfName(ragMatch.Section) : null,
            SourcePdfUrl = useRag ? ResolveSourcePdfUrl(ragMatch.Section) : null,
            SourcePdfLabel = useRag ? ResolveSourcePdfLabel(ragMatch.Section) : null,
            SmartQuery = smartQuery,
            Form = BuildSubmissionForm(category, action, translatedText, nlu),
            AvatarReaction = DetermineAvatarReaction(action, ragMatch.Section, dummyData, category),
            SuggestedOptions = BuildSuggestedOptions(category, action, useRag, dummyData, smartQuery),
            Reply = reply
        };
    }

    private static SmartErpQuery MergeReportFollowUp(
        SmartErpQuery current,
        ConversationContext? context,
        string lower,
        bool followUp)
    {
        var previous = context?.LastSmartQuery;
        var hasPreviousReport =
            string.Equals(previous?.QueryMode, "report", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(previous?.ReportType);

        var looksLikeReportRefinement =
            ContainsAnyTerm(lower, ["exclude", "excluding", "without", "over", "above", "greater than", "more than", "under", "below", "less than", "customer starts", "status"]);

        if (!followUp || !hasPreviousReport || !looksLikeReportRefinement)
        {
            return current;
        }

        var merged = CloneQuery(previous!);
        merged.SuggestedCategory = current.SuggestedCategory ?? previous!.SuggestedCategory;
        merged.SuggestedAction = "Check";
        merged.QueryMode = current.QueryMode ?? previous!.QueryMode ?? "report";
        merged.ReportType = current.ReportType ?? previous!.ReportType;
        merged.DateFrom = current.DateFrom ?? previous!.DateFrom;
        merged.DateTo = current.DateTo ?? previous!.DateTo;
        merged.MinAmount = current.MinAmount ?? previous!.MinAmount;
        merged.MaxAmount = current.MaxAmount ?? previous!.MaxAmount;
        merged.CustomerStartsWith = current.CustomerStartsWith ?? previous!.CustomerStartsWith;
        merged.Status = current.Status ?? previous!.Status;
        merged.SearchText = current.SearchText ?? previous!.SearchText;

        merged.ExcludedMonths = previous!.ExcludedMonths
            .Concat(current.ExcludedMonths)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        merged.ExcludedLetters = current.ExcludedLetters.Count > 0
            ? current.ExcludedLetters
            : previous!.ExcludedLetters;

        return merged;
    }

    private static SmartErpQuery CloneQuery(SmartErpQuery query)
    {
        return new SmartErpQuery
        {
            SuggestedCategory = query.SuggestedCategory,
            SuggestedAction = query.SuggestedAction,
            QueryMode = query.QueryMode,
            ReportType = query.ReportType,
            DateFrom = query.DateFrom,
            DateTo = query.DateTo,
            StartLetter = query.StartLetter,
            EndLetter = query.EndLetter,
            ExcludedLetters = query.ExcludedLetters.ToList(),
            ExcludedMonths = query.ExcludedMonths.ToList(),
            MinAmount = query.MinAmount,
            MaxAmount = query.MaxAmount,
            CustomerStartsWith = query.CustomerStartsWith,
            Status = query.Status,
            SearchText = query.SearchText
        };
    }

    private string? ResolveSourcePdfName(RagSection? section)
    {
        return BuildSourcePdfFileName(section);
    }

    private string? ResolveSourcePdfUrl(RagSection? section)
    {
        var pdfFileName = BuildSourcePdfFileName(section);
        return pdfFileName is not null
            ? $"/rag-viewer/{Uri.EscapeDataString(pdfFileName)}{BuildSourcePdfQuery(section)}"
            : null;
    }

    private static string ResolveSourcePdfLabel(RagSection? section)
    {
        return "(PDF)";
    }

    private static string BuildSourcePdfQuery(RagSection? section)
    {
        return string.IsNullOrWhiteSpace(section?.Title)
            ? string.Empty
            : $"?search={Uri.EscapeDataString(section.Title)}";
    }

    private static string? BuildSourcePdfFileName(RagSection? section)
    {
        if (string.IsNullOrWhiteSpace(section?.SourceFile))
        {
            return null;
        }

        return $"{Path.GetFileNameWithoutExtension(section.SourceFile)}.pdf";
    }

    private static string DetermineAvatarReaction(
        string action,
        RagSection? section,
        DummyErpLookupResult? dummyData,
        string category)
    {
        var actionDefinition = ErpAssistantSchemes.GetAction(category, action);

        if (actionDefinition?.RequiresForm == true)
        {
            return "form-generated";
        }

        if (action == "Check")
        {
            return dummyData?.HasMatch == true ? "database-success" : "error";
        }

        if (action == "Help" || action == "Create" || action == "Edit" || action == "Delete")
        {
            return section is not null ? "success" : "error";
        }

        return "success";
    }

    private static string? DetectCategory(string lower)
    {
        string? category = null;
        var categoryScore = 0;

        foreach (var scheme in ErpAssistantSchemes.All)
        {
            var score = scheme.Keywords.Count(keyword => ContainsAnyTerm(lower, [keyword]));
            if (score > categoryScore)
            {
                categoryScore = score;
                category = scheme.Category;
            }
        }

        return category;
    }

    private static string? DetectAction(string lower)
    {
        if (ContainsAnyTerm(lower, ErpAssistantSchemes.GetActionKeywords("Delete")))
            return "Delete";

        if (ContainsAnyTerm(lower, ErpAssistantSchemes.GetActionKeywords("Edit")))
            return "Edit";

        if (ContainsAnyTerm(lower, ErpAssistantSchemes.GetActionKeywords("Create")))
            return "Create";

        if (ContainsAnyTerm(lower, ErpAssistantSchemes.GetActionKeywords("Check")))
            return "Check";

        if (ContainsAnyTerm(lower, ErpAssistantSchemes.GetActionKeywords("Help")))
            return "Help";

        return null;
    }

    private static bool IsFollowUp(string lower)
    {
        return lower.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 6 ||
               ContainsAny(lower, FollowUpHints);
    }

    private static string BuildRetrievalQuery(
        string translatedText,
        SchemeResult scheme,
        ConversationContext? context)
    {
        var parts = new List<string>
        {
            translatedText,
            scheme.Category,
            scheme.Action
        };

        if (!string.IsNullOrWhiteSpace(context?.CurrentCategory) &&
            !parts.Contains(context.CurrentCategory, StringComparer.OrdinalIgnoreCase))
        {
            parts.Add(context.CurrentCategory);
        }

        return string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    private static bool ShouldUseRag(
        string action,
        string lower,
        SmartErpQuery smartQuery,
        RagMatch ragMatch,
        bool isRagIntent)
    {
        if (IsOperationalQuery(lower, smartQuery) && !isRagIntent)
        {
            return false;
        }

        if (!isRagIntent && action != "Help")
        {
            return false;
        }

        return isRagIntent &&
               ragMatch.Section != null &&
               ragMatch.Score >= 3;
    }

    private static bool IsCapabilityQuestion(string lower)
    {
        var asksCapability =
            ContainsAnyTerm(lower, ["what", "whats", "what's", "which", "list", "show", "tell"]) &&
            ContainsAnyTerm(lower, ["can", "able", "available", "support", "things", "thing"]);

        return asksCapability &&
               ContainsAnyTerm(lower, ["check", "create", "edit", "delete", "do", "actions", "action", "erp"]);
    }

    private async Task<UnifiedAssistantResult> BuildCapabilityResultAsync(
        string input,
        string detectedLanguage,
        string translatedText,
        string lower,
        string capabilitySummary,
        GroqRouteDecision? routeDecision,
        ConversationContext? context)
    {
        var requestedAction = NormalizeAction(routeDecision?.Action) ?? DetectAction(lower);
        var groqReply = await _groqRagResponseService.GenerateCapabilityReplyAsync(
            translatedText,
            capabilitySummary,
            requestedAction,
            context);

        if (!string.IsNullOrWhiteSpace(groqReply))
        {
            return new UnifiedAssistantResult
            {
                OriginalText = input.Trim(),
                DetectedLanguage = detectedLanguage,
                TranslatedText = translatedText,
                Action = requestedAction,
                AvatarReaction = "success",
                SuggestedOptions = BuildCapabilityOptions(requestedAction),
                Reply = groqReply
            };
        }

        return new UnifiedAssistantResult
        {
            OriginalText = input.Trim(),
            DetectedLanguage = detectedLanguage,
            TranslatedText = translatedText,
            Action = requestedAction,
            AvatarReaction = "success",
            SuggestedOptions = BuildCapabilityOptions(requestedAction),
            Reply = BuildCapabilityFallback(requestedAction)
        };
    }

    private static string BuildCapabilityFallback(string? requestedAction)
    {
        var lines = new List<string>
        {
            requestedAction is null
                ? "Here are the ERP things I can help with:"
                : $"Here are the ERP things I can {requestedAction.ToLowerInvariant()}:",
            string.Empty
        };

        foreach (var scheme in ErpAssistantSchemes.All)
        {
            var actions = scheme.Actions
                .Where(action => requestedAction is null || action.Name.Equals(requestedAction, StringComparison.OrdinalIgnoreCase))
                .Select(action => action.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (actions.Count == 0)
            {
                continue;
            }

            lines.Add($"{scheme.Category}: {string.Join(", ", actions)}");
        }

        lines.Add(string.Empty);
        lines.Add("Examples:");
        if (requestedAction is null || requestedAction == "Check")
        {
            lines.Add("- Check inventory for PRD200");
            lines.Add("- Show sales report between February and June");
            lines.Add("- Give me the employee list");
        }

        if (requestedAction is null || requestedAction == "Create")
        {
            lines.Add("- Create invoice");
        }

        if (requestedAction is null || requestedAction == "Help")
        {
            lines.Add("- Tell me steps to create invoice");
        }

        return string.Join("\n", lines);
    }

    private static string BuildCapabilitySummary()
    {
        var lines = new List<string>();
        foreach (var scheme in ErpAssistantSchemes.All)
        {
            var actions = scheme.Actions.Select(action =>
            {
                var formText = action.RequiresForm ? "generates form" : "no form";
                return $"{action.Name} ({formText})";
            });
            lines.Add($"{scheme.Category}: {string.Join(", ", actions)}");
        }

        return string.Join("\n", lines);
    }

    private static bool IsCapabilityRoute(GroqRouteDecision? routeDecision)
    {
        return routeDecision?.Route?.Equals("capability", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static bool IsGeneralRoute(GroqRouteDecision? routeDecision)
    {
        return routeDecision?.Route?.Equals("general", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static bool IsErpRoute(GroqRouteDecision? routeDecision)
    {
        return routeDecision?.Route?.Equals("erp", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string? NormalizeCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return null;
        }

        return ErpAssistantSchemes.All
            .Select(scheme => scheme.Category)
            .FirstOrDefault(value => value.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static string? NormalizeAction(string? action)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            return null;
        }

        var allowed = new[] { "Check", "Create", "Edit", "Delete", "Help" };
        return allowed.FirstOrDefault(value => value.Equals(action.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsErpRequest(
        string lower,
        string? detectedCategory,
        SmartErpQuery smartQuery,
        bool isRagIntent,
        bool isOperationalQuery,
        bool followUp,
        ConversationContext? context,
        GroqRouteDecision? routeDecision)
    {
        if (IsErpRoute(routeDecision))
        {
            return true;
        }

        if ((!string.IsNullOrWhiteSpace(detectedCategory) ||
             !string.IsNullOrWhiteSpace(smartQuery.SuggestedCategory)) &&
            (HasExplicitErpTerm(lower) || HasBusinessDataTerm(lower) || HasErpIdentifier(lower)))
        {
            return true;
        }

        if (HasErpIdentifier(lower))
        {
            return true;
        }

        if (HasExplicitErpTerm(lower))
        {
            return true;
        }

        var smartLooksOperational =
            string.Equals(smartQuery.QueryMode, "report", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(smartQuery.QueryMode, "list", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(smartQuery.ReportType);

        if (smartLooksOperational && HasBusinessDataTerm(lower))
        {
            return true;
        }

        if (followUp && HasActiveErpContext(context) && LooksLikeErpFollowUp(lower, isRagIntent, isOperationalQuery))
        {
            return true;
        }

        return false;
    }

    private static bool HasActiveErpContext(ConversationContext? context)
    {
        return !string.IsNullOrWhiteSpace(context?.CurrentCategory) ||
               !string.IsNullOrWhiteSpace(context?.CurrentAction) ||
               context?.LastSmartQuery is not null;
    }

    private static bool IsCasualGeneralMessage(string lower)
    {
        var normalized = System.Text.RegularExpressions.Regex.Replace(lower.Trim(), @"\s+", " ");
        normalized = normalized.Trim('.', '!', '?', ',', ';', ':', '"', '\'');

        return ContainsAnyTerm(normalized, [
            "hi", "hello", "hey", "good morning", "good afternoon", "good evening",
            "how are you", "how are you doing", "are you ok", "are you okay",
            "thank you", "thanks", "thank", "nice", "cool", "great", "ok", "okay",
            "who are you", "what is your name", "tell me a joke"
        ]);
    }

    private static bool IsNonErpGeneralQuestion(string lower)
    {
        return ContainsAnyTerm(lower, [
                   "not related to erp", "non erp", "non-erp", "anything even not related",
                   "anything not related", "anything else", "normal chat", "general chat"
               ]) ||
               (ContainsAnyTerm(lower, ["can i ask", "may i ask", "can we talk"]) &&
                ContainsAnyTerm(lower, ["anything", "not related", "other things", "non erp", "non-erp"]));
    }

    private static bool LooksLikeErpFollowUp(string lower, bool isRagIntent, bool isOperationalQuery)
    {
        return isOperationalQuery ||
               (isRagIntent && (HasBusinessDataTerm(lower) || HasExplicitErpTerm(lower) || ContainsAnyTerm(lower, ["it", "that", "this"]))) ||
               ContainsAnyTerm(lower, ["exclude", "excluding", "without", "over", "above", "below", "under", "status", "same", "that record", "this report"]);
    }

    private static bool HasExplicitErpTerm(string lower)
    {
        if (ContainsAnyTerm(lower, ["erp", "module", "screen", "menu", "transaction", "workflow"]))
        {
            return true;
        }

        return ErpAssistantSchemes.All
            .SelectMany(scheme => scheme.Keywords)
            .Any(keyword => ContainsAnyTerm(lower, [keyword]));
    }

    private static bool HasBusinessDataTerm(string lower)
    {
        return ContainsAnyTerm(lower, [
            "sales", "invoice", "order", "inventory", "stock", "employee", "staff",
            "customer", "vendor", "product", "warehouse", "payment", "delivery"
        ]);
    }

    private static bool HasErpIdentifier(string lower)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(
            lower,
            @"\b(?:prd|inv|so|po|dr|emp|pay|grn)[-_]?\d+\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    private static bool IsProceduralRagIntent(
        string lower,
        SmartErpQuery smartQuery,
        bool isOperationalQuery,
        bool isDataLookupIntent)
    {
        if (!ContainsAnyTerm(lower, RagIntentHints))
        {
            return false;
        }

        if (ContainsAnyTerm(lower, [
            "steps", "step", "guide", "navigate", "path", "instruction", "instructions",
            "tutorial", "process", "procedure", "screen", "module", "menu", "click", "select"
        ]))
        {
            return true;
        }

        if (System.Text.RegularExpressions.Regex.IsMatch(
            lower,
            @"\b(?:how\s+(?:to|do\s+i|can\s+i)|where\s+(?:to|do\s+i|can\s+i))\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            return true;
        }

        if (ContainsAnyTerm(lower, ["help"]) &&
            ContainsAnyTerm(lower, ["create", "edit", "delete", "post", "generate", "make"]))
        {
            return true;
        }

        return !isOperationalQuery &&
               !isDataLookupIntent &&
               string.Equals(smartQuery.SuggestedAction, "Help", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDataLookupIntent(string lower, SmartErpQuery smartQuery, bool isOperationalQuery)
    {
        if (isOperationalQuery || HasErpIdentifier(lower))
        {
            return true;
        }

        if (string.Equals(smartQuery.QueryMode, "lookup", StringComparison.OrdinalIgnoreCase) &&
            HasBusinessDataTerm(lower) &&
            (string.IsNullOrWhiteSpace(smartQuery.SuggestedAction) ||
             string.Equals(smartQuery.SuggestedAction, "Check", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return HasBusinessDataTerm(lower) &&
               ContainsAnyTerm(lower, [
                   "where is", "where are", "status", "available", "availability",
                   "remaining", "current", "latest", "record", "records"
               ]);
    }

    private static bool CanForceCheckAction(string? action)
    {
        return string.IsNullOrWhiteSpace(action) ||
               string.Equals(action, "Check", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(action, "Help", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsOperationalQuery(string lower, SmartErpQuery smartQuery)
    {
        if (string.Equals(smartQuery.QueryMode, "report", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(smartQuery.QueryMode, "list", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(smartQuery.ReportType))
        {
            return true;
        }

        return ContainsAnyTerm(lower, OperationalQueryHints);
    }

    private static bool ContainsAnyTerm(string text, IEnumerable<string> terms)
    {
        var padded = $" {text} ";
        return terms.Any(term =>
        {
            var normalized = term.Trim().ToLowerInvariant();
            return normalized.Contains(' ', StringComparison.Ordinal)
                ? padded.Contains($" {normalized} ", StringComparison.Ordinal)
                : System.Text.RegularExpressions.Regex.IsMatch(
                    text,
                    $@"(?<![a-z0-9]){System.Text.RegularExpressions.Regex.Escape(normalized)}(?![a-z0-9])",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        });
    }

    private static bool ContainsAny(string text, IEnumerable<string> keywords)
    {
        return keywords.Any(keyword => text.Contains(keyword, StringComparison.Ordinal));
    }

    private async Task<string> BuildReplyAsync(
        string category,
        string action,
        string translatedText,
        NluResult nlu,
        RagSection? section,
        bool useRag,
        DummyErpLookupResult? dummyData,
        ConversationContext? context)
    {
        if (!useRag)
        {
            return BuildNluReply(category, action, translatedText, nlu, dummyData);
        }

        var groqReply = section is null
            ? null
            : await _groqRagResponseService.GenerateReplyAsync(
                translatedText,
                category,
                action,
                section,
                context);

        return !string.IsNullOrWhiteSpace(groqReply)
            ? groqReply
            : BuildActionReply(category, action, section);
    }

    private async Task<UnifiedAssistantResult> BuildGeneralChatResultAsync(
        string input,
        string detectedLanguage,
        string translatedText,
        ConversationContext? context)
    {
        var reply = await _groqRagResponseService.GenerateGeneralReplyAsync(
            input.Trim(),
            translatedText,
            detectedLanguage,
            context);

        return new UnifiedAssistantResult
        {
            OriginalText = input.Trim(),
            DetectedLanguage = detectedLanguage,
            TranslatedText = translatedText,
            AvatarReaction = string.IsNullOrWhiteSpace(reply) ? "error" : "success",
            SuggestedOptions = BuildGeneralSuggestedOptions(translatedText),
            Reply = !string.IsNullOrWhiteSpace(reply)
                ? reply
                : BuildGeneralChatFallback(translatedText)
        };
    }

    private static List<string> BuildGeneralSuggestedOptions(string translatedText)
    {
        var lower = translatedText.ToLowerInvariant();
        if (IsNonErpGeneralQuestion(lower) || IsCasualGeneralMessage(lower))
        {
            return
            [
                "What can you do?",
                "What can I check?",
                "Help me create invoice"
            ];
        }

        return
        [
            "What can I check?",
            "Check inventory for PRD200",
            "Help me create invoice"
        ];
    }

    private static string BuildGeneralChatFallback(string translatedText)
    {
        var lower = translatedText.ToLowerInvariant();
        if (IsNonErpGeneralQuestion(lower))
        {
            return "Yes, you can ask normal non-ERP questions too. I will answer general chat with Groq when it is available, and use ERP tools only when your message is about ERP data, forms, or guide steps.";
        }

        if (IsCasualGeneralMessage(lower))
        {
            return "I am doing well and ready to help. You can ask me ERP questions or normal questions.";
        }

        return "I could not reach Groq for a general reply right now. ERP requests can still use the built-in NLU, RAG, forms, and dummy database tools.";
    }

    private static UnifiedAssistantForm? BuildSubmissionForm(
        string category,
        string action,
        string translatedText,
        NluResult nlu)
    {
        var actionDefinition = ErpAssistantSchemes.GetAction(category, action);
        if (actionDefinition is null || !actionDefinition.RequiresForm || actionDefinition.Fields.Length == 0)
        {
            return null;
        }

        return new UnifiedAssistantForm
        {
            Category = category,
            Action = action,
            Title = $"{category} {action} ERP Form",
            SubmitLabel = $"Submit {action} to Dummy ERP",
            Fields = actionDefinition.Fields
                .Select(field => new UnifiedAssistantFormFieldValue
                {
                    Key = field.Key,
                    Label = field.Label,
                    Placeholder = field.Placeholder,
                    InputType = field.InputType,
                    Value = ResolveFieldValue(field.Key, translatedText, nlu)
                })
                .ToList()
        };
    }

    private static string ResolveFieldValue(string key, string translatedText, NluResult nlu)
    {
        if (nlu.Entities.TryGetValue(key, out var exactValue))
        {
            return exactValue;
        }

        if (key.Contains("product", StringComparison.OrdinalIgnoreCase) &&
            nlu.Entities.TryGetValue("product", out var product))
        {
            return product;
        }

        if (key.Contains("quantity", StringComparison.OrdinalIgnoreCase) &&
            nlu.Entities.TryGetValue("quantity", out var quantity))
        {
            return quantity;
        }

        if (key.Contains("date", StringComparison.OrdinalIgnoreCase) &&
            nlu.Entities.TryGetValue("date", out var date))
        {
            return date;
        }

        return string.Empty;
    }

    private static string BuildNluReply(
        string category,
        string action,
        string translatedText,
        NluResult nlu,
        DummyErpLookupResult? dummyData)
    {
        if (dummyData is not null && dummyData.Title.Contains("sales report", StringComparison.OrdinalIgnoreCase))
        {
            return BuildReportReply(category, action, translatedText, nlu, dummyData);
        }

        var lines = new List<string>();

        if (dummyData is not null)
        {
            lines.Add($"{dummyData.Title}:");
            lines.AddRange(FormatDummyDataLines(dummyData));
        }

        AddBlankLineIfNeeded(lines);
        if (ErpAssistantSchemes.GetAction(category, action)?.RequiresForm == true)
        {
            lines.Add("Fill the form below to prepare an ERP submission payload.");
        }
        else
        {
            lines.Add($"If you want, continue with: {BuildSupportedActionSuggestion(category)}.");
        }

        return string.Join("\n", lines);
    }

    private static void AddBlankLineIfNeeded(List<string> lines)
    {
        if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[^1]))
        {
            lines.Add(string.Empty);
        }
    }

    private static string BuildSupportedActionSuggestion(string category)
    {
        var actions = ErpAssistantSchemes.GetScheme(category)?
            .Actions
            .Select(action => $"{action.Name} {category}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];

        return actions.Count > 0
            ? string.Join(", ", actions)
            : $"Help {category}";
    }

    private static List<string> BuildActionOptions(string category)
    {
        return ErpAssistantSchemes.GetScheme(category)?
            .Actions
            .Select(action => $"{action.Name} {category}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(4)
            .ToList() ?? [$"Help {category}"];
    }

    private static List<string> BuildCapabilityOptions(string? requestedAction)
    {
        if (string.Equals(requestedAction, "Check", StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                "Check inventory for PRD200",
                "Show sales report between February and June",
                "Give me the employee list"
            ];
        }

        if (string.Equals(requestedAction, "Create", StringComparison.OrdinalIgnoreCase))
        {
            return ["Create invoice", "Create sales order", "Create employee"];
        }

        if (string.Equals(requestedAction, "Edit", StringComparison.OrdinalIgnoreCase))
        {
            return ["Edit invoice INV-1001", "Edit order SO-1001", "Edit employee EMP-1001"];
        }

        if (string.Equals(requestedAction, "Delete", StringComparison.OrdinalIgnoreCase))
        {
            return ["Delete order SO-1001", "Delete invoice INV-1001", "Delete employee EMP-1008"];
        }

        return
        [
            "What can I check?",
            "Create invoice",
            "Tell me steps to create invoice"
        ];
    }

    private static List<string> BuildSuggestedOptions(
        string category,
        string action,
        bool useRag,
        DummyErpLookupResult? dummyData,
        SmartErpQuery? smartQuery)
    {
        if (string.Equals(action, "Help", StringComparison.OrdinalIgnoreCase) || useRag)
        {
            return
            [
                $"Check {category}",
                $"Create {category}",
                $"What can I do with {category}?"
            ];
        }

        if (ErpAssistantSchemes.GetAction(category, action)?.RequiresForm == true)
        {
            return
            [
                $"Check {category}",
                $"Help {category}",
                $"What can I edit in {category}?"
            ];
        }

        if (dummyData is not null && dummyData.Title.Contains("sales report", StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                "Exclude March",
                "Show unpaid invoices over RM1000",
                "Show sales report for April"
            ];
        }

        if (smartQuery is not null &&
            (string.Equals(smartQuery.QueryMode, "report", StringComparison.OrdinalIgnoreCase) ||
             !string.IsNullOrWhiteSpace(smartQuery.ReportType)))
        {
            return
            [
                "Exclude March",
                "Show details for May",
                "Show customer starts with A"
            ];
        }

        return category switch
        {
            "Orders" =>
            [
                "Create sales order",
                "Help me create delivery request",
                "Check order SO-1001"
            ],
            "Invoices" =>
            [
                "Create invoice",
                "Show sales report between February and June",
                "Check unpaid invoices"
            ],
            "Inventory" =>
            [
                "Check inventory for PRD200",
                "Create inventory item",
                "Help inventory"
            ],
            "Employees" =>
            [
                "Give me the employee list",
                "Create employee",
                "Edit employee EMP-1001"
            ],
            _ => BuildCapabilityOptions(null)
        };
    }

    private static string BuildReportReply(
        string category,
        string action,
        string translatedText,
        NluResult nlu,
        DummyErpLookupResult dummyData)
    {
        var lines = new List<string>
        {
            $"{dummyData.Title}:"
        };
        lines.AddRange(FormatDummyDataLines(dummyData));

        lines.Add(string.Empty);
        lines.Add($"Request: {translatedText}");
        lines.Add("You can continue with another report range, or ask for invoice details for a specific month.");

        return string.Join("\n", lines);
    }

    private static List<string> FormatDummyDataLines(DummyErpLookupResult dummyData)
    {
        var formatted = new List<string>();
        foreach (var line in dummyData.Lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var recordLines = FormatDummyDataLine(dummyData.Title, line);
            if (formatted.Count > 0 && recordLines.Count > 1)
            {
                formatted.Add(string.Empty);
            }

            formatted.AddRange(recordLines);
        }

        return formatted;
    }

    private static List<string> FormatDummyDataLine(string title, string line)
    {
        var parts = line
            .Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToList();

        if (parts.Count <= 1)
        {
            return [line];
        }

        if (title.Contains("invoice", StringComparison.OrdinalIgnoreCase) &&
            !title.Contains("sales report", StringComparison.OrdinalIgnoreCase) &&
            parts.Count >= 9)
        {
            return
            [
                parts[0],
                $"Type: {parts[1]}",
                $"Customer/Vendor: {parts[2]}",
                parts[3],
                $"Status: {parts[4]}",
                $"Date: {parts[5]}",
                parts[6],
                parts[7],
                parts[8]
            ];
        }

        if (title.Contains("inventory", StringComparison.OrdinalIgnoreCase) && parts.Count >= 5)
        {
            return
            [
                parts[0],
                $"Product: {parts[1]}",
                parts[2],
                parts[3],
                parts[4]
            ];
        }

        if (title.Contains("orders", StringComparison.OrdinalIgnoreCase) && parts.Count >= 9)
        {
            return
            [
                parts[0],
                parts[1],
                parts[2],
                parts[3],
                parts[4],
                parts[5],
                $"Status: {parts[6]}",
                parts[7],
                parts[8]
            ];
        }

        if (title.Contains("employees", StringComparison.OrdinalIgnoreCase) && parts.Count >= 5)
        {
            return
            [
                parts[0],
                $"Name: {parts[1]}",
                $"Department: {parts[2]}",
                $"Title: {parts[3]}",
                $"Status: {parts[4]}"
            ];
        }

        if (title.Contains("sales report", StringComparison.OrdinalIgnoreCase))
        {
            return parts;
        }

        return parts;
    }

    private static string BuildActionReply(string category, string action, RagSection? section)
    {
        if (section is null)
        {
            return
                "I could not find the ERP guide steps for this request.\n\n" +
                $"Try saying: Help {category} or Create {category}.";
        }

        var lines = new List<string>
        {
            $"Module: {section.Title}",
            $"Path: {section.Path}",
            "",
            "Purpose:",
            section.Purpose
        };

        if (section.Steps.Any())
        {
            lines.Add("");
            lines.Add("Steps:");
            lines.AddRange(section.Steps.Select((step, index) => $"{index + 1}. {step}"));
        }

        lines.Add("");
        lines.Add($"You can continue by typing: Check {category}, Edit {category}, Delete {category}, or Help {category}.");

        return string.Join("\n", lines);
    }

    public async Task<UnifiedAssistantSubmissionResult> SubmitFormAsync(UnifiedAssistantForm form)
    {
        return await _dummyErpApiClient.SubmitAsync(form)
               ?? new UnifiedAssistantSubmissionResult
               {
                   Success = false,
                   Title = "Dummy ERP submission",
                   Message = "No response was returned from the dummy ERP API."
               };
    }
}

public class UnifiedAssistantResult
{
    public string OriginalText { get; set; } = string.Empty;
    public string DetectedLanguage { get; set; } = "en";
    public string TranslatedText { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string? Action { get; set; }
    public int RagScore { get; set; }
    public NluResult? Nlu { get; set; }
    public RagSection? Section { get; set; }
    public string? SourcePdfName { get; set; }
    public string? SourcePdfUrl { get; set; }
    public string? SourcePdfLabel { get; set; }
    public SmartErpQuery? SmartQuery { get; set; }
    public UnifiedAssistantForm? Form { get; set; }
    public string AvatarReaction { get; set; } = "success";
    public List<string> SuggestedOptions { get; set; } = new();
    public string Reply { get; set; } = string.Empty;
}

public class UnifiedAssistantForm
{
    public string Category { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string SubmitLabel { get; set; } = string.Empty;
    public List<UnifiedAssistantFormFieldValue> Fields { get; set; } = new();
}

public class UnifiedAssistantFormFieldValue
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Placeholder { get; set; } = string.Empty;
    public string InputType { get; set; } = "text";
    public string Value { get; set; } = string.Empty;
}

public class UnifiedAssistantSubmissionResult
{
    public bool Success { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public List<string> Details { get; set; } = new();
}

public class ConversationContext
{
    public string? CurrentCategory { get; set; }
    public string? CurrentAction { get; set; }
    public SmartErpQuery? LastSmartQuery { get; set; }
}

public record SchemeResult(string Category, string Action);
