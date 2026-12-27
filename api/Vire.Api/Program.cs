using Microsoft.EntityFrameworkCore;
using Vire.Api;
using Vire.Api.Accounts;
using Vire.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Vire"))
        .UseSnakeCaseNamingConvention());
builder.AddAccounts();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseRateLimiter();

app.MapHealthChecks("/api/health");

var api = app.MapGroup("/api").DisableCookieRedirect().AddEndpointFilter<CsrfFilter>();
api.MapAccounts();

app.Run();
