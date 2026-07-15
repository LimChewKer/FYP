namespace ErpTranslateNluRagApp.Services.Schemes;

public static class ErpAssistantSchemes
{
    public static readonly ErpAssistantScheme[] All =
    [
        OrdersAssistantScheme.Definition,
        InvoicesAssistantScheme.Definition,
        InventoryAssistantScheme.Definition,
        EmployeesAssistantScheme.Definition
    ];

    public static IEnumerable<string> GetActionKeywords(string actionName)
    {
        return All
            .SelectMany(scheme => scheme.Actions)
            .Where(action => action.Name.Equals(actionName, StringComparison.OrdinalIgnoreCase))
            .SelectMany(action => action.Keywords)
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    public static ErpAssistantScheme? GetScheme(string category)
    {
        return All.FirstOrDefault(scheme =>
            scheme.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
    }

    public static ErpAssistantAction? GetAction(string category, string actionName)
    {
        return GetScheme(category)?
            .Actions
            .FirstOrDefault(action => action.Name.Equals(actionName, StringComparison.OrdinalIgnoreCase));
    }
}

public record ErpAssistantScheme(string Category, string[] Keywords, ErpAssistantAction[] Actions);

public record ErpAssistantAction(
    string Name,
    string[] Keywords,
    bool RequiresForm,
    ErpAssistantFormField[] Fields);

public record ErpAssistantFormField(string Key, string Label, string Placeholder, string InputType = "text");
