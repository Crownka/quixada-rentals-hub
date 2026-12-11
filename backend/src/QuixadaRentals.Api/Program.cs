using Dapper;
using QuixadaRentals.Api.Database;
using QuixadaRentals.Api.Endpoints;
using QuixadaRentals.Api.Jobs;
using QuixadaRentals.Api.Parsing;
using QuixadaRentals.Api.Repositories;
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
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.Configure<ExpirationJobOptions>(
    builder.Configuration.GetSection(ExpirationJobOptions.SectionName));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();
builder.Services.AddSingleton<ListingMessageParser>();
builder.Services.AddSingleton<XmlListingParser>();
builder.Services.AddSingleton<XmlFeedGenerator>();
builder.Services.AddScoped<IIngestionRepository, DapperIngestionRepository>();
builder.Services.AddScoped<IJobRepository, DapperJobRepository>();
builder.Services.AddScoped<IngestionService>();
builder.Services.AddScoped<ListingExpirationService>();
builder.Services.AddHostedService<ListingExpirationBackgroundService>();

var app = builder.Build();

app.UseCors("FrontendCors");

app.MapHealthEndpoints();
app.MapIngestionEndpoints();
app.MapListingsEndpoints();
app.MapLogsEndpoints();
app.MapJobsEndpoints();

app.Run();

public partial class Program;
