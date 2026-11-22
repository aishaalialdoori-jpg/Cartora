namespace Cartora.Services
{
    public static class UploadsLocation
    {
        // Where uploaded photos are stored:
        //  - the "Storage:UploadsPath" setting, if you set one
        //  - on Azure App Service: the persistent HOME drive (survives every redeploy)
        //  - on your computer: wwwroot/uploads
        public static string Resolve(IWebHostEnvironment env, IConfiguration config)
        {
            var configured = config["Storage:UploadsPath"];
            if (!string.IsNullOrWhiteSpace(configured)) return configured;

            var onAzure = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME"));
            var home = Environment.GetEnvironmentVariable("HOME");
            if (onAzure && !string.IsNullOrEmpty(home))
                return Path.Combine(home, "data", "uploads");

            return Path.Combine(env.WebRootPath, "uploads");
        }
    }
}
