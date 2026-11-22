using System.Text;
using System.Xml.Linq;
using Cartora.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    public class SeoController : Controller
    {
        private readonly CartoraDbContext _db;

        public SeoController(CartoraDbContext db)
        {
            _db = db;
        }

        [HttpGet("/robots.txt")]
        [ResponseCache(Duration = 3600)]
        public IActionResult Robots()
        {
            var sb = new StringBuilder();
            sb.AppendLine("User-agent: *");
            foreach (var path in new[] { "/Admin", "/Cart", "/Checkout", "/Account", "/Orders", "/stripe" })
                sb.AppendLine($"Disallow: {path}");
            sb.AppendLine();
            sb.AppendLine($"Sitemap: {Request.Scheme}://{Request.Host}/sitemap.xml");

            return Content(sb.ToString(), "text/plain", Encoding.UTF8);
        }

        [HttpGet("/sitemap.xml")]
        [ResponseCache(Duration = 3600)]
        public async Task<IActionResult> Sitemap()
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

            var paths = new List<string>
            {
                "/", "/Products", "/shipping", "/returns", "/faq", "/contact", "/privacy", "/terms"
            };

            var categories = await _db.Categories.AsNoTracking()
                .Where(c => c.IsActive).Select(c => c.Slug).ToListAsync();
            paths.AddRange(categories.Select(s => $"/Products?category={Uri.EscapeDataString(s)}"));

            var products = await _db.Products.AsNoTracking()
                .Where(p => p.IsActive && p.IsApproved).Select(p => p.Slug).ToListAsync();
            paths.AddRange(products.Select(s => $"/Products/Details/{Uri.EscapeDataString(s)}"));

            var doc = new XDocument(
                new XElement(ns + "urlset",
                    paths.Select(p => new XElement(ns + "url", new XElement(ns + "loc", baseUrl + p)))));

            return Content("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + doc.ToString(),
                           "application/xml", Encoding.UTF8);
        }
    }
}