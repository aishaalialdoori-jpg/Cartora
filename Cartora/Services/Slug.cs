using System.Text.RegularExpressions;

namespace Cartora.Services
{
    public static class Slug
    {
        // "Women's Fashion & Co" becomes "women-s-fashion-co"
        public static string Make(string? text)
        {
            var s = (text ?? string.Empty).Trim().ToLowerInvariant();
            s = Regex.Replace(s, "[^a-z0-9]+", "-").Trim('-');
            if (s.Length > 100) s = s.Substring(0, 100).Trim('-');
            return s.Length == 0 ? "item" : s;
        }
    }
}