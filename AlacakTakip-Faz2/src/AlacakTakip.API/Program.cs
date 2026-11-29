using System.Text.Json.Serialization;
using AlacakTakip.API.Infrastructure;
using AlacakTakip.Application;
using AlacakTakip.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:Default bulunamadı. 'dotnet user-secrets set' ile tanımlayın.");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString);

builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "AlacakTakip API v1"));
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();

// Integration testlerde WebApplicationFactory<Program> kullanabilmek için.
public partial class Program { }
