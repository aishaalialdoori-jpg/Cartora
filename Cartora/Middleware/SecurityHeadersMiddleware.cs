namespace Cartora.Middleware
{
    public class SecurityHeadersMiddleware
    {
        // Pages that must never appear in search engines
        private static readonly string[] PrivatePaths =
            { "/admin", "/cart", "/checkout", "/account", "/orders", "/stripe" };

        // What the browser is allowed to load. 'self' means "only from our own website".
        // Our pages use some small inline scripts and styles, so those are allowed;
        // everything from OTHER websites is blocked.
        private const string Csp =
            "default-src 'self'; " +
            "script-src 'self' 'unsafe-inline'; " +
            "style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data:; " +
            "font-src 'self'; " +
            "connect-src 'self'; " +
            "object-src 'none'; " +
            "base-uri 'self'; " +
            "form-action 'self'; " +
            "frame-ancestors 'none'";

        private readonly RequestDelegate _next;
        private readonly bool _enableCsp;

        public SecurityHeadersMiddleware(RequestDelegate next, bool enableCsp)
        {
            _next = next;
            _enableCsp = enableCsp;
        }

        public Task InvokeAsync(HttpContext context)
        {
            var headers = context.Response.Headers;

            headers["X-Content-Type-Options"] = "nosniff";                 // no guessing file types
            headers["X-Frame-Options"] = "DENY";                           // nobody can put us in a frame
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";

            if (_enableCsp)
                headers["Content-Security-Policy"] = Csp;

            var path = context.Request.Path;
            foreach (var p in PrivatePaths)
            {
                if (path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase))
                {
                    headers["X-Robots-Tag"] = "noindex, nofollow";
                    break;
                }
            }

            return _next(context);
        }
    }
}