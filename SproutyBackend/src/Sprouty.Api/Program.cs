using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Sprouty.Api.Health;
using Sprouty.Api.Middleware;
using Sprouty.Api.OpenApi;
using Sprouty.Application.Interfaces;
using Sprouty.Application.Services;
using Sprouty.Domain.Entities;
using Sprouty.Infrastructure;
using Sprouty.Infrastructure.Persistence;
using Sprouty.Infrastructure.Settings;
using System.Text;
using System.Threading.RateLimiting;
using Sprouty.Api.BackgroundServices;
using Sprouty.Infrastructure.Services;
using Sprouty.Api.Services;

using System.Text.Json.Serialization;
namespace Sprouty.Api
{
    public class Program
    {
        private const string FrontendCorsPolicy = "Frontend";

        // Used by AuthController: [EnableRateLimiting(Program.AuthRateLimitPolicy)]
        public const string AuthRateLimitPolicy = "auth";

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            // Enums are sent as names ("NeedsWater"), not numbers (2).
            builder.Services.AddControllers()
                .AddJsonOptions(options =>
                    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

            // Swagger/OpenAPI reads these options, so it also shows enums as names.
            builder.Services.ConfigureHttpJsonOptions(options =>
                options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

            // CORS: lets a deployed frontend on another address call the API.
            // In development the Angular proxy is used, so this is only needed after deployment.
            var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                                 ?? new[] { "http://localhost:4200" };
            builder.Services.AddCors(options =>
                options.AddPolicy(FrontendCorsPolicy, policy => policy
                    .WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()));
            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi(options =>
            {
                options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            });

            builder.Services.AddTransient<BearerSecuritySchemeTransformer>();

            // Register DbContext
            builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(
                                                     builder.Configuration.GetConnectionString("DefaultConnection")));


            // Register Application and Infrastructure services
            builder.Services.AddInfrastructure();

            builder.Services.AddSingleton<ISerialConnectionService, SerialConnectionService>();
            builder.Services.AddScoped<IDeviceManagementService, DeviceManagementService>();

            builder.Services.AddSingleton<ISensorReadingStore, InMemorySensorReadingStore>();
            builder.Services.AddHostedService<SerialSensorReaderService>();

            builder.Services.AddHostedService<SerialReadingPersistenceService>();



            builder.Services.AddScoped<IAuthService, AuthService>();


            // Register Plant Type service for Dependency Injection.
            builder.Services.AddScoped<IPlantTypeService, PlantTypeService>();


            // Register Sensor Processing service.
            builder.Services.AddScoped<ISensorProcessingService,SensorProcessingService>();


            // Register Plant service (Plant CRUD).
            builder.Services.AddScoped<IPlantService, PlantService>();


            // Register Plant Readings service (readings history, latest reading, add reading).
            builder.Services.AddScoped<IPlantReadingService, PlantReadingService>();

            // Configure Email Settings (SMTP) for Password Reset and Notifications
            builder.Services.Configure<EmailSettings>(
                builder.Configuration.GetSection("EmailSettings"));

            // Configure JWT authentication and token validation.
            // Jwt:Key lives in User Secrets (never in appsettings.json or GitHub).
            var jwtKey = builder.Configuration["Jwt:Key"];
            if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
            {
                throw new InvalidOperationException(
                    "Jwt:Key is missing or shorter than 32 characters. " +
                    "Right-click Sprouty.Api > Manage User Secrets and add { \"Jwt\": { \"Key\": \"<at least 32 characters>\" } }.");
            }

            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = builder.Configuration["Jwt:Issuer"],

                        ValidateAudience = true,
                        ValidAudience = builder.Configuration["Jwt:Audience"],

                        ValidateLifetime = true,

                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
                    };
                });

            // Rate limiting: /api/auth/* allows N requests per minute per IP address
            // (protects login and forgot-password from password guessing and email spam).
            var authPerMinute = builder.Configuration.GetValue("RateLimiting:AuthPerMinute", 10);
            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                options.AddPolicy(AuthRateLimitPolicy, httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = authPerMinute,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));

                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        context.HttpContext.Response.Headers.RetryAfter =
                            ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                    }

                    await context.HttpContext.Response.WriteAsJsonAsync(
                        new ProblemDetails
                        {
                            Status = StatusCodes.Status429TooManyRequests,
                            Title = "Too Many Requests",
                            Detail = "Too many attempts. Please wait a minute and try again."
                        },
                        options: null,
                        contentType: "application/problem+json",
                        cancellationToken: cancellationToken);
                };
            });

            // GET /health: API is running and the database is reachable.
            builder.Services.AddHealthChecks()
                .AddCheck<DatabaseHealthCheck>("database");

            var app = builder.Build();

            // إنشاء الجداول تلقائياً في داتابيز السيرفر عند التشغيل
            using (var scope = app.Services.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                dbContext.Database.Migrate();
            }

            // Handle application exceptions globally
            app.UseMiddleware<ExceptionHandlingMiddleware>();

            // Configure the HTTP request pipeline.
            app.MapOpenApi();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint(
                    "/openapi/v1.json",
                    "Sprouty API v1");
            });

            // In Development the Angular proxy talks to the API over http://localhost:5170, which both the
            // "http" and "https" profiles listen on. Redirecting that to https would break the proxy
            // (the browser would be sent to another origin), so redirect only outside Development.
            if (!app.Environment.IsDevelopment())
            {
                app.UseHttpsRedirection();
            }

            app.UseCors(FrontendCorsPolicy);

            app.UseAuthentication();

            // A valid token whose user no longer exists gets 401 (not a 500 later on).
            app.UseMiddleware<UserExistsMiddleware>();

            app.UseAuthorization();

            app.UseRateLimiter();

            app.MapHealthChecks("/health", new HealthCheckOptions
            {
                ResponseWriter = WriteHealthResponse
            });

            app.MapControllers();

            app.Run();
        }

        // {"status":"Healthy","checks":[{"name":"database","status":"Healthy","description":"..."}]}
        private static Task WriteHealthResponse(HttpContext context, HealthReport report)
        {
            return context.Response.WriteAsJsonAsync(new
            {
                status = report.Status.ToString(),
                checkedAt = DateTime.UtcNow,
                checks = report.Entries.Select(entry => new
                {
                    name = entry.Key,
                    status = entry.Value.Status.ToString(),
                    description = entry.Value.Description
                })
            });
        }
    }
}
