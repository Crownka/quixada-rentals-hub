using Dapper;
using QuixadaRentals.Api.Database;
using QuixadaRentals.Api.Endpoints;
using QuixadaRentals.Api.Parsing;
using QuixadaRentals.Api.Repositories;
using QuixadaRentals.Api.Services;
using QuixadaRentals.Api.Xml;

DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();
builder.Services.AddSingleton<ListingMessageParser>();
builder.Services.AddSingleton<XmlListingParser>();
builder.Services.AddSingleton<XmlFeedGenerator>();
builder.Services.AddScoped<IIngestionRepository, DapperIngestionRepository>();
builder.Services.AddScoped<IngestionService>();

var app = builder.Build();

app.MapHealthEndpoints();
app.MapIngestionEndpoints();
app.MapListingsEndpoints();
app.MapLogsEndpoints();

app.Run();

public partial class Program;
