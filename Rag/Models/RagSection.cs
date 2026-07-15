namespace ErpRagBlazorApp.Rag.Models;

public class RagSection
{
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    public string Purpose { get; set; } = "";
    public List<string> Steps { get; set; } = new();
    public string SourceFile { get; set; } = "";
}
