using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Pbs.Api.Common;
using Pbs.Api.Data;
using Pbs.Api.Features.Admin;
using Pbs.Api.Features.Auth;
using Pbs.Api.Features.Blog;
using Pbs.Api.Features.Bookings;
using Pbs.Api.Features.Inventory;
using Pbs.Api.Features.Leaves;
using Pbs.Api.Features.Notifications;
using Pbs.Api.Features.Payments;
using Pbs.Api.Features.PublicCatalog;
using Pbs.Api.Features.Reception;
using Pbs.Api.Features.Reports;
using Pbs.Api.Features.Rosters;
using Pbs.Api.Features.Uploads;
using Pbs.Api.Hubs;
using Pbs.Api.Jobs;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opt =>
{
    opt.SwaggerDoc("v1", new OpenApiInfo { Title = "Phantom Barber PBS API", Version = "v1" });
    opt.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Nhập JWT access token (không cần gõ chữ Bearer)."
    });
    opt.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();

var dpBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("PhantomBarber.Pbs");
var dpKeyDir = builder.Configuration["DataProtection:KeyDirectory"];
if (!string.IsNullOrWhiteSpace(dpKeyDir))
{
    Directory.CreateDirectory(dpKeyDir);
    dpBuilder.PersistKeysToFileSystem(new DirectoryInfo(dpKeyDir));
}

builder.Services.Configure<ForwardedHeadersOptions>(opt =>
{
    opt.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

// Database (EF Core SQL Server, PhantomBarberDb UTC+7)
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// JWT Authentication
var jwtKey = builder.Configuration["Jwt:SecretKey"]
    ?? throw new InvalidOperationException("Jwt:SecretKey is required.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromSeconds(15)
        };
        opt.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                var accessToken = ctx.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs/reception"))
                    ctx.Token = accessToken;
                return Task.CompletedTask;
            },
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                await ctx.Response.WriteAsync(JsonSerializer.Serialize(
                    ApiResponse<object>.Fail("UNAUTHORIZED", "Phiên đăng nhập không hợp lệ hoặc đã hết hạn."),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
            },
            OnForbidden = async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                await ctx.Response.WriteAsync(JsonSerializer.Serialize(
                    ApiResponse<object>.Fail("FORBIDDEN", "Bạn không có quyền thực hiện thao tác này."),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
            }
        };
    });
builder.Services.AddAuthorization();

// Pillar 1: Rate Limiting (429 RATE_LIMITED)
builder.Services.AddRateLimiter(opt =>
{
    opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opt.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(JsonSerializer.Serialize(
            ApiResponse<object>.Fail("RATE_LIMITED", "Bạn thao tác quá nhanh, vui lòng thử lại sau ít phút."),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }), ct);
    };

    opt.AddFixedWindowLimiter("public", o =>
    {
        o.PermitLimit = 120;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
    opt.AddFixedWindowLimiter("auth-strict", o =>
    {
        o.PermitLimit = 20;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
    opt.AddFixedWindowLimiter("booking-strict", o =>
    {
        o.PermitLimit = 30;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
});

// Pillar 2: Response Compression (Brotli + Gzip)
builder.Services.AddResponseCompression(opt =>
{
    opt.EnableForHttps = true;
    opt.Providers.Add<BrotliCompressionProvider>();
    opt.Providers.Add<GzipCompressionProvider>();
    opt.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/json"]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

// Pillar 4: Named HttpClients with 15s hard timeout
builder.Services.AddHttpClient("Turnstile", client =>
{
    client.BaseAddress = new Uri("https://challenges.cloudflare.com/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHttpClient("PayOS", client =>
{
    var baseUrl = builder.Configuration["PayOS:BaseUrl"] ?? "https://api-merchant.payos.vn";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
});

// Dev CORS (frontend Vite :5173)
builder.Services.AddCors(opt =>
{
    opt.AddPolicy("DevCors", p => p
        .WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

// Common & Feature Services (Phase 1 & 2)
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<PolicyService>();
builder.Services.AddSingleton<GuestCookieHelper>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AdminPolicyService>();
builder.Services.AddScoped<UploadService>();
builder.Services.AddScoped<PublicCatalogService>();
builder.Services.AddScoped<AdminBranchService>();
builder.Services.AddScoped<AdminCatalogService>();
builder.Services.AddScoped<AdminTeamService>();
builder.Services.AddScoped<AdminViolationService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<ReceptionQueryService>();
builder.Services.AddScoped<ReceptionService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<RosterService>();
builder.Services.AddScoped<ShiftSwapService>();
builder.Services.AddScoped<LeaveService>();
builder.Services.AddScoped<BlogManageService>();
builder.Services.AddScoped<NotificationsService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<IReceptionNotifier, SignalRReceptionNotifier>();
builder.Services.AddHostedService<MinuteCronWorker>();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseResponseCompression();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseCors("DevCors");
}

// Static uploads directory
var uploadsRoot = Path.GetFullPath(
    builder.Configuration["Uploads:RootPath"] ?? "uploads",
    app.Environment.ContentRootPath);
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsRoot),
    RequestPath = "/uploads"
});

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<ReceptionHub>("/hubs/reception");

app.Run();
