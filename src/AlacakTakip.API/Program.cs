using System.Text;
using System.Text.Json.Serialization;
using AlacakTakip.API.Authentication;
using AlacakTakip.API.Infrastructure;
using AlacakTakip.API.Logging;
using AlacakTakip.Application;
using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Payments;
using AlacakTakip.Infrastructure;
using AlacakTakip.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using AlacakTakip.API.Webhooks;
using Microsoft.EntityFrameworkCore;
using AlacakTakip.API.OpenApi;

// Uygulama tam ayağa kalkmadan önceki hatalar da (ör. eksik ayar) loglanabilsin diye geçici logger.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Serilog: ayarlar appsettings.json'dan; maskeleme her zaman koddan eklenir (ayarla kapatılamaz).
    builder.Services.AddSerilog((services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.With<SensitiveDataMaskingEnricher>());

    var connectionString = builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:Default bulunamadı. 'Kullanıcı Gizli Anahtarlarını Yönet' ile tanımlayın.");

    var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
    jwtOptions.Validate();

    builder.Services.AddApplication();
    var redisConnectionString = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
    var rabbitMqUri = builder.Configuration.GetConnectionString("RabbitMq")
        ?? throw new InvalidOperationException("ConnectionStrings:RabbitMq tanımlı değil (user-secrets).");
    builder.Services.AddInfrastructure(connectionString, redisConnectionString, rabbitMqUri);

    builder.Services.AddSingleton(jwtOptions);
    builder.Services.AddSingleton<ITokenService, JwtTokenService>();
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

    var approvalOptions = builder.Configuration.GetSection(PaymentApprovalOptions.SectionName).Get<PaymentApprovalOptions>()
        ?? new PaymentApprovalOptions();
    builder.Services.AddSingleton(approvalOptions);


    var webhookOptions = builder.Configuration.GetSection(WebhookOptions.SectionName).Get<WebhookOptions>()
        ?? new WebhookOptions();
    webhookOptions.Validate();
    builder.Services.AddSingleton(webhookOptions);
    builder.Services.AddSingleton<WebhookSignatureVerifier>();

    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtOptions.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtOptions.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = JwtClaimNames.UniqueName,
                RoleClaimType = JwtClaimNames.Role
            };
        });

    // Varsayılan kural: aksi belirtilmedikçe HER endpoint giriş yapmış kullanıcı ister.
    builder.Services
        .AddAuthorizationBuilder()
        .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

    builder.Services
        .AddControllers()
        .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

    builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    var app = builder.Build();

    // Docker demo ortamı için: boş veritabanında şemayı kendiliğinden kurar.
    // Varsayılan kapalı; canlıda migration'lar deploy hattında, uygulamadan ayrı ve kontrollü uygulanır.
    if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
    {
        await using var migrationScope = app.Services.CreateAsyncScope();
        var dbContext = (DbContext)migrationScope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    // Her HTTP isteği için tek özet satır: yöntem, yol, durum kodu, süre, kullanıcı.
    app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
            diagnostics.Set("UserName", httpContext.User.Identity?.Name ?? "anonymous");
    });

    app.UseExceptionHandler();
    app.UseStatusCodePages();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi().AllowAnonymous();
        app.UseSwaggerUI(o =>
        {
            o.SwaggerEndpoint("/openapi/v1.json", "AlacakTakip API v1");
            o.DocumentTitle = "Alacak & Tahsilat Yönetimi API";
            o.EnablePersistAuthorization(); // girilen token sayfa yenilense de korunur
        });
        await DevelopmentDataSeeder.SeedAsync(app.Services);
    }

    app.UseHttpsRedirection();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException) // dotnet ef araçları host'u bilerek durdurur; o hata değil
{
    Log.Fatal(ex, "Uygulama başlatılamadı");
}
finally
{
    Log.CloseAndFlush();
}

// Integration testlerde WebApplicationFactory<Program> kullanabilmek için.
public partial class Program { }