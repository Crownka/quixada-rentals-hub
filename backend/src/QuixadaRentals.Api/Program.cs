using Dapper;
using Microsoft.Extensions.Options;
using QuixadaRentals.Api.Database;
using QuixadaRentals.Api.Endpoints;
using QuixadaRentals.Api.Jobs;
using QuixadaRentals.Api.Parsing;
using QuixadaRentals.Api.Repositories;
using QuixadaRentals.Api.Security;
using QuixadaRentals.Api.Services;
using QuixadaRentals.Api.Xml;

DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>();

if (allowedOrigins is null || allowedOrigins.Length == 0)
{
    allowedOrigins = ["http://localhost:3000"];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendCors", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .WithHeaders("Content-Type", "Accept", AdminKeyValidator.HeaderName)
            .AllowAnyMethod();
    });
});

builder.Services.Configure<ExpirationJobOptions>(
    builder.Configuration.GetSection(ExpirationJobOptions.SectionName));
builder.Services.Configure<AdminAuthOptions>(
    builder.Configuration.GetSection(AdminAuthOptions.SectionName));
builder.Services.Configure<IngestionSettings>(
    builder.Configuration.GetSection(IngestionSettings.SectionName));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();
builder.Services.AddSingleton<AdminKeyValidator>();
builder.Services.AddSingleton<ListingMessageParser>();
builder.Services.AddSingleton<WhatsAppExportParser>();
builder.Services.AddSingleton<WhatsAppWebhookParser>();
builder.Services.AddSingleton<XmlListingParser>();
builder.Services.AddSingleton<XmlFeedGenerator>();
builder.Services.AddScoped<IIngestionRepository, DapperIngestionRepository>();
builder.Services.AddScoped<IJobRepository, DapperJobRepository>();
builder.Services.AddScoped<IngestionService>();
builder.Services.AddScoped<ListingExpirationService>();
builder.Services.AddHostedService<ListingExpirationBackgroundService>();

var app = builder.Build();

app.UseCors("FrontendCors");

// Rotas públicas.
app.MapHealthEndpoints();
app.MapListingsEndpoints();

// Rotas administrativas: exigem o header X-Admin-Key (503 se a chave não estiver configurada).
var adminRoutes = app.MapGroup(string.Empty)
    .AddEndpointFilter<AdminKeyEndpointFilter>();

adminRoutes.MapIngestionEndpoints();
adminRoutes.MapLogsEndpoints();
adminRoutes.MapJobsEndpoints();
adminRoutes.MapWebhookEndpoints();

app.Run();

public partial class Program;
