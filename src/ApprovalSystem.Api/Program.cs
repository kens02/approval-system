using System.IdentityModel.Tokens.Jwt;
using System.Text;
using ApprovalSystem.Api.Tenancy;
using ApprovalSystem.Application.Abstractions;
using ApprovalSystem.Application.Auth;
using ApprovalSystem.Infrastructure.Applications;
using ApprovalSystem.Infrastructure.Auth;
using ApprovalSystem.Infrastructure.LeaveBalances;
using ApprovalSystem.Infrastructure.Masters;
using ApprovalSystem.Infrastructure.Notifications;
using ApprovalSystem.Infrastructure.Persistence;
using ApprovalSystem.Infrastructure.Persistence.Seed;
using ApprovalSystem.Infrastructure.Printing;
using ApprovalSystem.Infrastructure.Statistics;
using ApprovalSystem.Infrastructure.Tenants;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpContextTenantContext>();
builder.Services.AddApprovalDbContext(builder.Configuration);
builder.Services.AddApprovalAuth(builder.Configuration);
builder.Services.AddApprovalApplications();
builder.Services.AddLeaveBalances();
builder.Services.AddMasters();
builder.Services.AddNotifications(builder.Configuration);
builder.Services.AddStatistics();
builder.Services.AddPrinting();
builder.Services.AddTenants();

var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? throw new InvalidOperationException("Missing Jwt configuration section.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                var store = context.HttpContext.RequestServices.GetRequiredService<IRevokedTokenStore>();
                var jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                if (jti is not null && store.IsRevoked(jti))
                {
                    context.Fail("Token has been revoked.");
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    await DevSeeder.SeedAsync(app.Services);
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "OK" }));
app.MapControllers();

app.Run();

public partial class Program { }
