using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// 0. Who is the current organization? (read from the login token)
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantProvider, HttpTenantProvider>();
builder.Services.AddScoped<EngineeringCenter.Infrastructure.Services.TechnicianAssignmentService>();
builder.Services.AddScoped<EngineeringCenter.Infrastructure.Services.InventoryService>();
builder.Services.AddScoped<EngineeringCenter.Infrastructure.Services.TicketService>();
builder.Services.AddScoped<EngineeringCenter.Infrastructure.Services.PeriodicMaintenanceService>();
builder.Services.AddScoped<EngineeringCenter.Infrastructure.Services.DeviceImporter>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<EngineeringCenter.Infrastructure.Services.ModuleAccess>();
builder.Services.AddHostedService<EngineeringCenter.Api.PeriodicMaintenanceWorker>();

// 1. Add database connection
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// 2. Add Authentication (JWT)
// The signing key is a secret: it must come from user-secrets or an environment
// variable (Jwt__Key), never from a file committed to git.
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException(
        "Jwt:Key is missing or shorter than 32 characters. Set it with " +
        "'dotnet user-secrets set \"Jwt:Key\" \"<random 32+ chars>\"' or the Jwt__Key environment variable.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };

        // --- ADDED LOGGING TO CATCH TOKEN ERRORS ---
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                Console.WriteLine("=========== TOKEN FAILED ===========");
                Console.WriteLine(context.Exception.Message);
                Console.WriteLine("====================================");
                return Task.CompletedTask;
            }
        };
        
    });

builder.Services.AddControllers();
// Only the configured frontend origins may call the API (see Cors:Origins).
var allowedOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Move existing data into the default organization and create the platform owner.
// If the database has not been updated yet, the app still starts and says what to do.
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await TenancyBootstrap.RunAsync(db, app.Configuration, app.Logger);
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Tenancy setup failed. Did you run Update-Database?");
}


app.UseCors("Frontend");
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization(); 

app.MapControllers();
app.Run();