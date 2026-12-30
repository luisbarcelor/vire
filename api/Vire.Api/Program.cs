using Microsoft.EntityFrameworkCore;
using Vire.Api;
using Vire.Api.Accounts;
using Vire.Api.Data;
using Vire.Api.Emails;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Vire"))
        .UseSnakeCaseNamingConvention());
builder.AddAccounts();
builder.Services.AddOptions<EmailOptions>()
    .Bind(builder.Configuration.GetSection(EmailOptions.Section))
    .Validate(options => options.SiteUrl is { IsAbsoluteUri: true }, "Email:SiteUrl must be one complete address.")
    .ValidateOnStart();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();

var app = builder.Build();

if (args is [TestEmailCommand.Name, .. var arguments])
{
    Environment.ExitCode = await TestEmailCommand.RunAsync(app.Services.GetRequiredService<IEmailSender>(), arguments);
    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseRateLimiter();

app.MapHealthChecks("/api/health");

var api = app.MapGroup("/api").DisableCookieRedirect().AddEndpointFilter<CsrfFilter>();
api.MapAccounts();

app.Run();
