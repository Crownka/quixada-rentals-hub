using QuixadaRentals.Api.Database;
using QuixadaRentals.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();

var app = builder.Build();

app.MapHealthEndpoints();

app.Run();

public partial class Program;
