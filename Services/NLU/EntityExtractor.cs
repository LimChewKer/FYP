using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ERPVoiceAvatarApp.Services.NLU;

public class EntityExtractor
{
    public Dictionary<string, string> Extract(string text)
    {
        var entities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(text))
            return entities;

        // Very simple date detection (month name or year)
        var dateMatch = Regex.Match(
            text,
            @"\b(january|february|march|april|may|june|july|august|september|october|november|december|\d{4})\b",
            RegexOptions.IgnoreCase);

        if (dateMatch.Success)
            entities["date"] = dateMatch.Value;

        // Quantity (any integer)
        var qtyMatch = Regex.Match(text, @"\b\d+\b");
        if (qtyMatch.Success)
            entities["quantity"] = qtyMatch.Value;

        // Product id pattern: prd123 or itemA, itemB etc.
        var productMatch = Regex.Match(
            text,
            @"\b(prd\d+|item[a-zA-Z]\w*)\b",
            RegexOptions.IgnoreCase);

        if (productMatch.Success)
            entities["product"] = productMatch.Value;

        return entities;
    }
}
