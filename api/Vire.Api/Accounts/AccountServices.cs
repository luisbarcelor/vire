using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Vire.Api.Data;

namespace Vire.Api.Accounts;

public static class AccountServices
{
    public const string AttemptsPolicy = "account-attempts";
    public const int MinimumPasswordLength = 15;
    public const int MaximumPasswordLength = 128;

    public static void AddAccounts(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.Configure<AccountOptions>(builder.Configuration.GetSection(AccountOptions.Section));

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddAuthorization();

        services
            .AddIdentityCore<AppUser>(options =>
            {
                options.Stores.SchemaVersion = IdentitySchemaVersions.Version2;
                options.User.RequireUniqueEmail = true;
                // The user name is the email, which is validated separately.
                options.User.AllowedUserNameCharacters = "";

                options.Password.RequiredLength = MinimumPasswordLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddPasswordValidator<GuessablePasswordValidator>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddTokenProvider<DataProtectorTokenProvider<AppUser>>(TokenOptions.DefaultProvider);

        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));
        // Checked on every request, so that a password reset signs out every device at once and not within 30 minutes.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        services.AddSingleton<SignUpTokens>();
        services.AddSingleton<AccountEmails>();
        services.AddHostedService(provider => provider.GetRequiredService<AccountEmails>());

        // OWASP's recommendation for PBKDF2 with SHA-512, which is what Identity uses.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 220_000);

        services.ConfigureApplicationCookie(options =>
        {
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;

            // Browsers only accept the "__Host-" prefix over HTTPS, which local development doesn't use.
            if (builder.Environment.IsDevelopment())
            {
                options.Cookie.Name = "vire";
            }
            else
            {
                options.Cookie.Name = "__Host-vire";
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            }
        });

        // These keys encrypt the cookie. Without shared storage, every new container would sign everyone out.
        services.AddDataProtection().SetApplicationName("vire").PersistKeysToDbContext<AppDbContext>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AttemptsPolicy, context =>
            {
                var limit = context.RequestServices.GetRequiredService<IOptions<AccountOptions>>().Value;

                return RateLimitPartition.GetFixedWindowLimiter(
                    ClientKey(context.Connection.RemoteIpAddress),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limit.AttemptsPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                    });
            });
        });
    }

    /// <summary>One home connection usually owns a whole IPv6 /64, so its addresses share a limit.</summary>
    public static string ClientKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }
}
