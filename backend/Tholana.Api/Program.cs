using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Tholana.Api.Data;
using Tholana.Api.Hubs;
using Tholana.Api.Models;
using Tholana.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var databaseProvider = builder.Configuration["Database:Provider"] ?? "SqlServer";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (!databaseProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase) &&
    string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
}

var jwtKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes long.");
if (!builder.Environment.IsDevelopment() && jwtKey.Contains("REPLACE_WITH_A_SECRET", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Set a unique Jwt:SigningKey secret before running outside Development.");

// Database providers: SQL Server (local development), MySQL (Huawei Cloud RDS), and PostgreSQL (Render).
builder.Services.AddDbContext<TholanaDbContext>(options =>
{
    if (databaseProvider.Equals("MySql", StringComparison.OrdinalIgnoreCase))
    {
        var mySqlVersion = Version.Parse(builder.Configuration["Database:MySqlVersion"] ?? "8.0.36");
        options.UseMySql(
            connectionString!,
            new MySqlServerVersion(mySqlVersion),
            mySql =>
            {
                mySql.MigrationsAssembly("Tholana.Migrations.MySql");
                mySql.EnableRetryOnFailure(3);
            });
    }
    else if (databaseProvider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
    {
        var postgresConnectionString = PostgreSqlConnectionStringFactory.Create(builder.Configuration);
        options.UseNpgsql(
            postgresConnectionString,
            postgreSql =>
            {
                postgreSql.MigrationsAssembly("Tholana.Migrations.PostgreSql");
                postgreSql.EnableRetryOnFailure(3);
            });
    }
    else if (databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(
            connectionString!,
            sqlServer => sqlServer.MigrationsAssembly("Tholana.Migrations.SqlServer"));
    }
    else
    {
        throw new InvalidOperationException(
            $"Unsupported Database:Provider '{databaseProvider}'. Use 'SqlServer', 'MySql', or 'PostgreSql'.");
    }
});
builder.Services.AddIdentityCore<AppUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<TholanaDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders();

// Password-reset links are short-lived and are invalidated after the password is changed.
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = TimeSpan.FromHours(1));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = System.Security.Claims.ClaimTypes.Name,
        RoleClaimType = System.Security.Claims.ClaimTypes.Role
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs/alerts"))
                context.Token = accessToken;
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddScoped<TokenService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddHttpClient();
var emailProvider = builder.Configuration["Email:Provider"];
if (string.Equals(emailProvider, "Mailjet", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddSingleton<IAppEmailSender, MailjetEmailSender>();
else if (string.Equals(emailProvider, "Brevo", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddSingleton<IAppEmailSender, BrevoEmailSender>();
else
    builder.Services.AddSingleton<IAppEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<EmailVerificationService>();
builder.Services.AddScoped<CaseStatusService>();
builder.Services.AddScoped<PhotoStorageService>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
    });
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("emailcode", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("tips", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 8,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

var app = builder.Build();

app.UseCors("Frontend");
if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<AlertHub>("/hubs/alerts");
app.MapGet("/health", () => Results.Ok(new { status = "ok", application = "Tholana API", environment = app.Environment.EnvironmentName }));

await DatabaseSeeder.InitializeAsync(app.Services, app.Configuration);
app.Run();
