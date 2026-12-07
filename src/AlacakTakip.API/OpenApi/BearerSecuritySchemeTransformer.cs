using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace AlacakTakip.API.OpenApi;

/// <summary>
/// OpenAPI dokümanına JWT Bearer güvenlik şemasını ve API açıklamasını ekler.
/// Swagger UI bunu görünce "Authorize" düğmesini gösterir; girilen token tüm isteklere eklenir.
/// </summary>
internal sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    private const string SchemeName = "Bearer";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "Alacak & Tahsilat Yönetimi API",
            Version = "v1",
            Description = """
                Cari, fatura, tahsilat, FIFO mahsup, maker-checker onay akışı, imzalı webhook, aging raporu ve hesap ekstresi.

                **Nasıl denenir:**
                1. `POST /api/auth/login` ile giriş yap (demo kullanıcılar: `maker` / `Maker123!`, `checker` / `Checker123!`, `admin` / `Admin123!`).
                2. Yanıttaki `accessToken` değerini kopyala.
                3. Sağ üstteki **Authorize** düğmesine tıkla ve token'ı yapıştır ("Bearer" yazmadan).
                """
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "POST /api/auth/login yanıtındaki accessToken (15 dakika geçerli)."
        };

        // Tüm endpoint'ler varsayılan olarak giriş ister (fallback policy); bu yüzden gereksinim doküman düzeyinde.
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(SchemeName, document)] = []
        });

        return Task.CompletedTask;
    }
}