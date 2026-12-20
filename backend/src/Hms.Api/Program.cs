using System.Reflection;
using Hms.Api.Endpoints;
using Hms.Application;
using Hms.Application.SystemStatus;
using Hms.Infrastructure;
using Hms.Infrastructure.Persistence;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Structured JSON logs outside development, so a log platform can search them by field.
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole();
}

builder.Services.AddSingleton(new ApplicationMetadata(
    Name: "HMS",
    Version: Assembly.GetExecutingAssembly()
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.0.0"));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

// Every error response uses the RFC 9457 "problem details" JSON shape, so the
// screens handle errors one way.
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // API description at /openapi/v1.json and a browsable reference at /scalar.
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapHealthEndpoints();
app.MapGroup("/api/v1").MapSystemEndpoints();

await app.Services.ApplyMigrationsIfEnabledAsync();
await app.RunAsync();
