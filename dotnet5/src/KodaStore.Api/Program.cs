using KodaStore.Api.Middlewares;
using Scalar.AspNetCore;
using KodaStore.Infrastructure;
using KodaStore.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity;
using KodaStore.Infrastructure.Seeding;
using KodaStore.Application.Security;
using KodaStore.Application;
using KodaStore.Infrastructure.Data;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;
using KodaStore.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using KodaStore.Application.Abstractions;

var builder = WebApplication.CreateBuilder(args);
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? throw new InvalidOperationException("JWT configuration is missing");

ValidateJwt(jwt);
var signingKey = new SymmetricSecurityKey(DecodeSigningKey(jwt.SigningKeyBase64));

// Register CORS Configuration
builder.Services.AddCors(option =>
{
    option.AddPolicy("ReactClient", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)
            .AllowCredentials();
    });
});

// Scalar

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance ??= context.HttpContext.Request.Path.Value;
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    };
});

if (builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddDistributedMemoryCache();
}
else
{
    builder.Services.AddRedisCaching(builder.Configuration);
}

builder.Services.AddScoped<ICacheService, RedisCacheService>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(name: "sql-server", tags: ["ready"]);

// DbContext
builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddConcurrencyLimiter("category-writes", limiter =>
    {
        limiter.PermitLimit = 5;
        limiter.QueueLimit = 0;
    });
    options.AddPolicy("auth-register", ctx => ByIp(ctx, "register", 5, TimeSpan.FromMinutes(3)));
    options.AddPolicy("auth-login", ctx => ByIp(ctx, "login", 5, TimeSpan.FromMinutes(10)));
    options.AddPolicy("auth-refresh", ctx => ByIp(ctx, "refresh", 10, TimeSpan.FromMinutes(2)));
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(option =>
    {
        option.MapInboundClaims = false;
        option.IncludeErrorDetails = false;
        option.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = signingKey,
            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AppPolicies.CanManageCategory, policy =>
        policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin));

    options.AddPolicy(AppPolicies.CanManageProduct, policy =>
        policy.RequireAuthenticatedUser().RequireRole(AppRoles.Customer));
});


// Resilience
if (builder.Environment.IsDevelopment())
{
    builder.Services
        .AddHttpClient("Shipping", client =>
        {
            var baseUrl = builder.Configuration["ExternalServives:Shipping:BaseUrl"];

            client.BaseAddress = new Uri(baseUrl ?? throw new InvalidOperationException("Shiping baseUrl belum tersedia"));

            client.Timeout = Timeout.InfiniteTimeSpan;
        })
        .AddStandardResilienceHandler(options =>
        {
            // Timeout
            options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(12);

            // Retry
            options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
            options.Retry.MaxRetryAttempts = 2;
            options.Retry.Delay = TimeSpan.FromMilliseconds(500);
            options.Retry.UseJitter = true;
            options.Retry.DisableForUnsafeHttpMethods();

            // Circuit
            options.CircuitBreaker.FailureRatio = 0.5;
            options.CircuitBreaker.MinimumThroughput = 4;
            options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(20);
            options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(10);
        });
}

// Service
var app = builder.Build();

// Configure the HTTP request pipeline.

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    app.MapGet("/api/dev/redis-test", async (IDistributedCache cache, CancellationToken cancellationToken) =>
    {
        const string key = "connection-test";
        const string message = "Redis connection successfully";

        await cache.SetStringAsync(key, message, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
        }, cancellationToken);

        var result = await cache.GetStringAsync(key, cancellationToken);

        if (result != message)
        {
            return Results.Problem(statusCode: 503, detail: "Redis verification failed");
        }

        return Results.Ok(new
        {
            status = "Connected",
            key,
            value = result
        });
    });

    app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();

    using var scope = app.Services.CreateScope();

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    var bootstrapAdminEmail = app.Configuration["RoleBootstrap:AdminEmail"];

    await RoleSeedData.SeedAsync(roleManager, userManager, bootstrapAdminEmail);
}
else
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestTiming>();
app.UseHttpsRedirection();
app.UseCors("ReactClient");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks(
    "/health/live", new HealthCheckOptions
    {
        Predicate = _ => false
    }
);

app.MapHealthChecks(
    "/health/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready")
    }
).AllowAnonymous();

app.MapControllers();

app.Run();

static void ValidateJwt(JwtOptions jwtOption)
{
    if (string.IsNullOrWhiteSpace(jwtOption.Issuer))
        throw new InvalidOperationException("Jwt: Issuer is required.");

    if (string.IsNullOrWhiteSpace(jwtOption.Audience))
        throw new InvalidOperationException("Jwt: Audience is required.");

    if (jwtOption.AccessTokenMinutes is < 1 or > 60)
        throw new InvalidOperationException("Jwt: Access token minutes must be between 1 and 60.");
}

static byte[] DecodeSigningKey(string signingKeyBase64)
{
    byte[] signingKeyBytes;
    try
    {
        signingKeyBytes = Convert.FromBase64String(signingKeyBase64);
    }
    catch (FormatException exception)
    {
        throw new InvalidOperationException("Jwt: SigningKeyBase64 is not valid base64.", exception);
    }

    if (signingKeyBytes.Length < 32)
        throw new InvalidOperationException("JWT signing key must be at least 32 bytes.");

    return signingKeyBytes;
}

static RateLimitPartition<string> ByIp(HttpContext context, string name, int permit, TimeSpan window)
{
    var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    return RateLimitPartition.GetFixedWindowLimiter(
        $"{name}:{ip}",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permit,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true
        });
}

