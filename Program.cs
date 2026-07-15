using ErpTranslateNluRagApp.Components;
using ErpTranslateNluRagApp.Models;
using ERPTranslationDemo.Services;
using ErpTranslateNluRagApp.Services;
using Microsoft.AspNetCore.StaticFiles;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpClient<FreeTranslateProxy>();
builder.Services.AddHttpClient<DummyErpApiClient>((serviceProvider, client) =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var baseUrl = configuration["DummyErpApi:BaseUrl"] ?? "https://localhost:7055";
    client.BaseAddress = new Uri(baseUrl);
});
builder.Services.AddHttpClient<GroqRagResponseService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddHttpClient<SmartErpQueryInterpreterService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddSingleton<NluMlNetService>();
builder.Services.AddSingleton<ERPVoiceAvatarApp.Services.NLU.IntentClassifier>();
builder.Services.AddSingleton<ERPVoiceAvatarApp.Services.NLU.EntityExtractor>();
builder.Services.AddSingleton<ERPVoiceAvatarApp.Services.NLU.NLUProcessor>();
builder.Services.AddSingleton<ErpRagBlazorApp.Rag.Runtime.RagStore>();
builder.Services.AddSingleton<ErpRagBlazorApp.Rag.Runtime.RagService>();
builder.Services.AddSingleton<DummyErpDatabaseService>();
builder.Services.AddSingleton<UnifiedAssistantService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();

var provider = new FileExtensionContentTypeProvider();
provider.Mappings[".glb"] = "model/gltf-binary";

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = provider
});

app.UseAntiforgery();

app.MapPost("/api/dummy-erp/query", (DummyErpQueryRequest request, DummyErpDatabaseService service) =>
{
    var result = service.Lookup(request.Category, request.TranslatedText, request.Nlu, request.SmartQuery);
    return Results.Ok(result);
});

app.MapPost("/api/dummy-erp/submit", (DummyErpSubmitRequest request, DummyErpDatabaseService service) =>
{
    var result = service.Submit(request.Form);
    return Results.Ok(result);
});

app.MapGet("/api/dummy-erp/inventory", (DummyErpDatabaseService service) =>
{
    var result = service.Lookup("Inventory", string.Empty, new ERPVoiceAvatarApp.Services.NLU.NluResult());
    return Results.Ok(result);
});

app.MapGet("/api/dummy-erp/orders", (DummyErpDatabaseService service) =>
{
    var result = service.Lookup("Orders", string.Empty, new ERPVoiceAvatarApp.Services.NLU.NluResult());
    return Results.Ok(result);
});

app.MapGet("/api/dummy-erp/invoices", (DummyErpDatabaseService service) =>
{
    var result = service.Lookup("Invoices", string.Empty, new ERPVoiceAvatarApp.Services.NLU.NluResult());
    return Results.Ok(result);
});

app.MapGet("/api/dummy-erp/employees", (DummyErpDatabaseService service) =>
{
    var result = service.Lookup("Employees", string.Empty, new ERPVoiceAvatarApp.Services.NLU.NluResult());
    return Results.Ok(result);
});

app.MapGet("/rag-viewer/{fileName}", (string fileName, string? search, IWebHostEnvironment env) =>
{
    var safeFileName = Path.GetFileName(Uri.UnescapeDataString(fileName));
    if (!safeFileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
    {
        return Results.NotFound();
    }

    var ragFolder = Path.Combine(env.ContentRootPath, "RagData");
    var candidates = new[]
    {
        Path.Combine(ragFolder, safeFileName),
        Path.Combine(ragFolder, "Pdf", safeFileName),
        Path.Combine(ragFolder, "PDF", safeFileName),
        Path.Combine(ragFolder, "SourcePdf", safeFileName),
        Path.Combine(ragFolder, "OriginalPdf", safeFileName)
    };

    if (!candidates.Any(File.Exists))
    {
        return Results.Text(
            $"Source PDF '{safeFileName}' was not found. Place it in RagData/Pdf or RagData with the same name.",
            "text/plain");
    }

    var pdfUrl = $"/rag-source/{Uri.EscapeDataString(safeFileName)}";
    if (!string.IsNullOrWhiteSpace(search))
    {
        pdfUrl += $"#search={Uri.EscapeDataString(search)}";
    }

    var title = System.Net.WebUtility.HtmlEncode(safeFileName);
    var iframeUrl = System.Net.WebUtility.HtmlEncode(pdfUrl);
    var html =
        $$"""
        <!doctype html>
        <html lang="en">
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{title}}</title>
            <style>
                html, body {
                    height: 100%;
                    margin: 0;
                    background: #101935;
                    color: white;
                    font-family: Segoe UI, Arial, sans-serif;
                }
                header {
                    height: 52px;
                    display: flex;
                    align-items: center;
                    justify-content: space-between;
                    padding: 0 18px;
                    background: #071238;
                    box-shadow: 0 1px 0 rgba(255,255,255,0.12);
                }
                a {
                    color: #9ee7ff;
                    text-decoration: none;
                    font-weight: 700;
                }
                iframe {
                    width: 100%;
                    height: calc(100% - 52px);
                    border: 0;
                    background: white;
                }
            </style>
        </head>
        <body>
            <header>
                <strong>{{title}}</strong>
                <a href="{{iframeUrl}}" target="_self">Open PDF directly</a>
            </header>
            <iframe src="{{iframeUrl}}" title="{{title}}"></iframe>
        </body>
        </html>
        """;

    return Results.Content(html, "text/html");
});

app.MapGet("/rag-source/{fileName}", (string fileName, IWebHostEnvironment env) =>
{
    var safeFileName = Path.GetFileName(Uri.UnescapeDataString(fileName));
    if (!safeFileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
    {
        return Results.NotFound();
    }

    var ragFolder = Path.Combine(env.ContentRootPath, "RagData");
    var candidates = new[]
    {
        Path.Combine(ragFolder, safeFileName),
        Path.Combine(ragFolder, "Pdf", safeFileName),
        Path.Combine(ragFolder, "PDF", safeFileName),
        Path.Combine(ragFolder, "SourcePdf", safeFileName),
        Path.Combine(ragFolder, "OriginalPdf", safeFileName)
    };

    var pdfPath = candidates.FirstOrDefault(File.Exists);
    if (pdfPath is null)
    {
        return Results.Text(
            $"Source PDF '{safeFileName}' was not found. Place it in RagData/Pdf or RagData with the same name.",
            "text/plain");
    }

    var bytes = File.ReadAllBytes(pdfPath);
    return Results.File(bytes, "application/pdf", fileDownloadName: null, enableRangeProcessing: true);
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
