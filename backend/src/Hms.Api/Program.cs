using System.Reflection;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Hms.Api.Auth;
using Hms.Api.Endpoints;
using Hms.Api.Errors;
using Hms.Api.Requests;
using Hms.Api.Security;
using Hms.Api.Tenancy;
using Hms.Application;
using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Application.SystemStatus;
using Hms.Infrastructure;
using Hms.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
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

// Enums travel as their names ("Active", "Doctor"), which is readable and safe to reorder.
builder.Services.ConfigureHttpJsonOptions(json =>
    json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Every error response uses the RFC 9457 "problem details" JSON shape, so the
// screens handle errors one way. AppExceptionHandler maps expected failures.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddOpenApi();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<IRequestContext, RequestContext>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddHmsForwardedHeaders(builder.Configuration);
builder.Services.AddHmsRateLimits(builder.Configuration);
// Strict-Transport-Security outside development: once a browser has seen HTTPS, it never
// tries plain HTTP for a year.
builder.Services.AddHsts(hsts =>
{
    hsts.MaxAge = TimeSpan.FromDays(365);
    hsts.IncludeSubDomains = true;
});

// Session cookie. It carries the user's claims and a session id; the server-side session
// (user_sessions) decides on every request whether it is still valid (idle and absolute limits).
builder.Services
    .AddAuthentication(AuthService.Scheme)
    .AddCookie(AuthService.Scheme, cookie =>
    {
        cookie.Cookie.Name = "hms_session";
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SameSite = SameSiteMode.Strict;
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        cookie.ExpireTimeSpan = TimeSpan.FromDays(7);
        cookie.SlidingExpiration = false;
        cookie.Events = new CookieAuthenticationEvents
        {
            // An API answers 401/403; it never redirects to a login page.
            OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            },
            OnValidatePrincipal = async context =>
            {
                var principal = context.Principal;
                var valid = Guid.TryParse(principal?.FindFirstValue(HmsClaims.SessionId), out var sessionId)
                    && Guid.TryParse(principal?.FindFirstValue(HmsClaims.UserId), out var userId)
                    && await context.HttpContext.RequestServices.GetRequiredService<ISessionService>()
                        .ValidateAndTouchAsync(sessionId, userId, context.HttpContext.RequestAborted);
                if (!valid)
                {
                    // Idle too long, expired, logged out elsewhere, password changed or account disabled.
                    context.RejectPrincipal();
                }
            },
        };
    });

builder.Services.AddAuthorization(Policies.Register);
builder.Services.AddSingleton<IAuthorizationHandler, PasswordChangedHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemAuthorizationResultHandler>();

var app = builder.Build();

// First, so everything after (rate limits, sessions, the audit log) sees the real client address.
app.UseForwardedHeaders();
app.UseHmsSecurityHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // API description at /openapi/v1.json and a browsable reference at /scalar.
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseRouting();
app.UseAuthentication();
// After authentication (it compares the user's hospital) and before authorization and
// the endpoints (they rely on the scope it sets).
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthEndpoints();

var api = app.MapGroup("/api/v1");
api.MapSystemEndpoints();
api.MapPlatformEndpoints();
api.MapHospitalGroup()
    .MapPublicHospitalEndpoints()
    .MapHospitalAccountEndpoints()
    .MapHospitalSetupEndpoints()
    .MapHospitalBookingEndpoints().MapHospitalClinicEndpoints().MapHospitalVisitEndpoints().MapHospitalMessageEndpoints()
    .MapHospitalReportEndpoints();

await app.RunAsync();
