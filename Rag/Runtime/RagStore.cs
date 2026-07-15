using ErpRagBlazorApp.Rag.Models;
using ErpRagBlazorApp.Rag.Ingestion;

namespace ErpRagBlazorApp.Rag.Runtime;

public class RagStore
{
    public List<RagSection> Sections { get; } = new();

    public RagStore(IWebHostEnvironment env)
    {
        var txtFolder = Path.Combine(env.ContentRootPath, "RagData");

        if (!Directory.Exists(txtFolder))
            return;

        foreach (var file in Directory.GetFiles(txtFolder, "*.txt"))
        {
            var txt = File.ReadAllText(file);
            var sourceFile = Path.GetFileName(file);

            Sections.AddRange(TxtSectionParser.Parse(txt, sourceFile));
        }
    }
}
