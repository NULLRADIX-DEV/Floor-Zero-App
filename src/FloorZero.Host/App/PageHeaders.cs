using FloorZero.Host.App.Radio;

namespace FloorZero.Host.App;

// Shown origins may fill pictures, videos and frames, radio hosts only sound
public sealed class PageHeaders(IReadOnlyList<string> shownOrigins)
{
    public void Set(HttpResponse response, string authority)
    {
        response.Headers.ContentSecurityPolicy = Policy(authority);
        response.Headers.XContentTypeOptions = "nosniff";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers.CacheControl = "no-store";
    }

    // The names of these files hold a checksum
    public static void KeepAsset(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/assets"))
        {
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        }
    }

    private string Policy(string authority)
    {
        var shown = string.Concat(shownOrigins.Select(origin => $" {origin}"));
        var heard = string.Concat(RadioHosts.Origins.Select(origin => $" {origin}"));
        var framed = shown.Length == 0 ? "" : $"frame-src{shown}; ";
        return $"default-src 'none'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self'{shown}; media-src 'self'{heard}{shown}; {framed}"
            + $"connect-src 'self' ws://{authority}; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
    }
}
