using Microsoft.AspNetCore.HostFiltering;

namespace PlantOps.Web;

/// <summary>
/// The page has no login, so only this computer may use it. Listening on localhost is not enough:
/// any website open in the same browser can send requests to localhost.
/// </summary>
public static class LocalOnly
{
    public static void AddLocalOnly(this WebApplicationBuilder builder, int port)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.WebHost.ConfigureKestrel(options => options.ListenLocalhost(port));

        // Stops a website whose name was made to point to this computer (DNS rebinding).
        builder.Services.Configure<HostFilteringOptions>(options => options.AllowedHosts = ["localhost", "127.0.0.1", "[::1]"]);
    }

    public static void UseLocalOnly(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseHostFiltering();
        app.Use(async (context, next) =>
        {
            // Browsers do not apply the same-origin policy to WebSockets, which Blazor uses for every click.
            if (context.Request.Headers.Origin is [{ } origin, ..]
                && !string.Equals(origin, $"{context.Request.Scheme}://{context.Request.Host}", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            context.Response.Headers.ContentSecurityPolicy =
                "default-src 'self'; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            await next(context);
        });
    }
}
