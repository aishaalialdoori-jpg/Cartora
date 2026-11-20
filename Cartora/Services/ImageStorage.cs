using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using MimeKit;
using System.Data;
using System.Runtime.InteropServices;

namespace Cartora.Services
{
    // Saves and deletes uploaded pictures safely.
    // We never trust the file name or the "content type" the browser sends.
    // We look at the first bytes of the file to see what it REALLY is.
    public class ImageStorage
    {
        public const long MaxBytes = 3 * 1024 * 1024;   // 3 MB per photo

        private readonly IWebHostEnvironment _env;

        public ImageStorage(IWebHostEnvironment env)
        {
            _env = env;
        }

        // Returns (".jpg" / ".png" / ".webp", null) when the file is fine, or (null, "message") when not
        public async Task<(string? Ext, string? Error)> InspectAsync(IFormFile file)
        {
            var label = Path.GetFileName(file.FileName);

            if (file.Length == 0)
                return (null, $"{label} is empty.");
            if (file.Length > MaxBytes)
                return (null, $"{label} is bigger than 3 MB. Please make it smaller (squoosh.app is a free way).");

            var header = new byte[12];
            var read = 0;
            await using (var stream = file.OpenReadStream())
            {
                while (read < header.Length)
                {
                    var n = await stream.ReadAsync(header.AsMemory(read, header.Length - read));
                    if (n == 0) break;
                    read += n;
                }
            }

            if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
                return (".jpg", null);

            if (read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                          && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
                return (".png", null);

            if (read >= 12 && header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
                           && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P')
                return (".webp", null);

            return (null, $"{label} is not a JPG, PNG or WEBP picture.");
        }

        // Saves the file and returns its web address, for example /uploads/products/red-sneakers-3f9a1c2b.jpg
        public async Task<string> SaveAsync(IFormFile file, string ext, string subFolder, string namePrefix)
        {
            var folder = Path.Combine(_env.WebRootPath, "uploads", subFolder);
            Directory.CreateDirectory(folder);

            var name = $"{Slug.Make(namePrefix)}-{Guid.NewGuid().ToString("N").Substring(0, 8)}{ext}";
            var fullPath = Path.Combine(folder, name);

            await using var input = file.OpenReadStream();
            await using var output = File.Create(fullPath);
            await input.CopyToAsync(output);

            return $"/uploads/{subFolder}/{name}";
        }

        // Deletes a file we saved. Anything outside our two upload folders is ignored.
        public void Delete(string? webPath)
        {
            if (string.IsNullOrWhiteSpace(webPath)) return;

            string? sub = null;
            if (webPath.StartsWith("/uploads/products/", StringComparison.OrdinalIgnoreCase)) sub = "products";
            else if (webPath.StartsWith("/uploads/categories/", StringComparison.OrdinalIgnoreCase)) sub = "categories";
            if (sub == null) return;

            try
            {
                var fullPath = Path.Combine(_env.WebRootPath, "uploads", sub, Path.GetFileName(webPath));
                if (File.Exists(fullPath)) File.Delete(fullPath);
            }
            catch
            {
                // A file that can't be deleted must never break the page
            }
        }
    }
}