using ERPVoiceAvatarApp.Services.NLU;
using ErpRagBlazorApp.Rag.Models;

namespace ErpRagBlazorApp.Rag.Runtime;

public class RagService
{
    private readonly RagStore _store;

    public RagService(RagStore store)
    {
        _store = store;
    }

    public RagMatch Query(string question, NluResult? nlu = null)
    {
        question = (question ?? string.Empty).ToLowerInvariant();

        RagSection? best = null;
        int bestScore = 0;

        foreach (var section in _store.Sections)
        {
            int score = 0;

            if (question.Contains(section.Title.ToLowerInvariant()))
                score += 5;

            foreach (var word in section.Title.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (question.Contains(word.ToLowerInvariant()))
                    score += 2;
            }

            if (!string.IsNullOrWhiteSpace(section.Path) &&
                question.Contains(section.Path.ToLowerInvariant()))
            {
                score += 3;
            }

            if (nlu != null)
            {
                if (!string.IsNullOrWhiteSpace(nlu.Intent) &&
                    (section.Title.Contains(nlu.Intent, StringComparison.OrdinalIgnoreCase) ||
                     section.Path.Contains(nlu.Intent, StringComparison.OrdinalIgnoreCase) ||
                     section.Purpose.Contains(nlu.Intent, StringComparison.OrdinalIgnoreCase)))
                {
                    score += 2;
                }

                foreach (var entity in nlu.Entities.Values)
                {
                    if (string.IsNullOrWhiteSpace(entity))
                        continue;

                    if (section.Title.Contains(entity, StringComparison.OrdinalIgnoreCase))
                        score += 2;

                    if (section.Path.Contains(entity, StringComparison.OrdinalIgnoreCase))
                        score += 2;

                    if (section.Purpose.Contains(entity, StringComparison.OrdinalIgnoreCase))
                        score += 1;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                best = section;
            }
        }

        return new RagMatch
        {
            Section = bestScore > 0 ? best : null,
            Score = bestScore
        };
    }
}

public class RagMatch
{
    public RagSection? Section { get; set; }
    public int Score { get; set; }
}
