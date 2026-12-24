using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Milvasoft.Core.MultiLanguage.Manager;
using Milvasoft.Localization;
using Milvonion.Application.Utils.Constants;
using Milvonion.Application.Utils.Extensions;
using Milvonion.Infrastructure.Persistence.Context;
using Scalar.AspNetCore;
using System.Globalization;

namespace Milvonion.Api.AppStartup;

/// <summary>
/// Application builder and service collection extensions.
/// </summary>
public static partial class StartupExtensions
{
    /// <summary>
    /// Adds the required middleware to use the localization. Configures the options before add..
    /// </summary>
    /// <param name="app"></param>
    /// <returns></returns>
    public static IApplicationBuilder UseScalarWithOpenApi(this WebApplication app)
    {
        if (MilvonionExtensions.IsCurrentEnvProduction())
            return app;

        // Documentation is reachable without a token (deny-by-default fallback policy); it is never mapped in production.
        app.MapOpenApi(GlobalConstant.RoutePrefix + "/docs/{documentName}/docs.json").AllowAnonymous();

        app.MapScalarApiReference(endpointPrefix: $"/{GlobalConstant.RoutePrefix}/documentation", options =>
        {
            options.WithOpenApiRoutePattern($"/{GlobalConstant.RoutePrefix}/docs/v1.0/docs.json");
            options.WithDefaultHttpClient(ScalarTarget.JavaScript, ScalarClient.Axios);

            // The page carries no token: anyone who can open it would get the token's rights. Readers sign in (account/login)
            // and paste their own access token.
            options.WithTitle("Milvonion Api Reference")
                       .WithFavicon("https://demo.milvasoft.com/api/favicon.ico")
                       .WithDocumentDownloadType(DocumentDownloadType.None)
                       .EnableDarkMode()
                       .AddPreferredSecuritySchemes(JwtBearerDefaults.AuthenticationScheme)
                       .WithCustomCss(".darklight-reference-promo { display: none !important; } .darklight-reference { padding-bottom: 15px !important; } .open-api-client-button { display: none !important; }");
        }).AllowAnonymous();

        return app;
    }

    /// <summary>
    /// Adds the required middleware to use the localization. Configures the options before add..
    /// </summary>
    /// <param name="app"></param>
    /// <returns></returns>
    public static IApplicationBuilder UseRequestLocalization(this WebApplication app)
    {
        var supportedCultures = LanguagesSeed.Seed.Select(i => new CultureInfo(i.Code)).ToArray();

        var defaultLanguageCode = LanguagesSeed.Seed.First(l => l.IsDefault).Code;

        var options = new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture(defaultLanguageCode),
            SupportedCultures = supportedCultures,
            SupportedUICultures = supportedCultures,
            ApplyCurrentCultureToResponseHeaders = true
        };

        var defaultCulture = new CultureInfo(defaultLanguageCode);

        CultureInfo.CurrentCulture = defaultCulture;
        CultureInfo.CurrentUICulture = defaultCulture;
        CultureInfo.DefaultThreadCurrentCulture = defaultCulture;

        _ = new CultureSwitcher(defaultLanguageCode);

        return app.UseRequestLocalization(options);
    }

    /// <summary>
    /// Adds the required middleware to serve static files. Configures the options before adding.
    /// </summary>
    /// <param name="app">The <see cref="IApplicationBuilder"/> instance.</param>
    /// <returns>The <see cref="IApplicationBuilder"/> instance.</returns>
    public static IApplicationBuilder UseStaticFiles(this WebApplication app)
    {
        app.UseStaticFiles($"/{GlobalConstant.RoutePrefix}");

        return app;
    }

    /// <summary>
    /// Creates database if not exists.
    /// </summary>
    /// <param name="app">The <see cref="IApplicationBuilder"/> instance.</param>
    /// <returns>The <see cref="IApplicationBuilder"/> instance.</returns>
    public static async Task<IApplicationBuilder> CreateDatabaseIfNotExistsAsync(this WebApplication app)
    {
        using (var serviceScope = app.Services.GetService<IServiceScopeFactory>().CreateScope())
        {
            var factory = serviceScope.ServiceProvider.GetRequiredService<MilvonionDbContextScopedFactory>();
            await factory.CreateDbContext().Database.MigrateAsync();
        }

        return app;
    }
}
