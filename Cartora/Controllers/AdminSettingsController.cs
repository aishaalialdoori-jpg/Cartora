using Cartora.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cartora.Controllers
{
    // Admin > Store information: the text the owner can change without touching code
    [Authorize(Roles = "Admin")]
    [Route("Admin/Settings")]
    public class AdminSettingsController : Controller
    {
        private readonly SiteSettingsService _settings;

        public AdminSettingsController(SiteSettingsService settings)
        {
            _settings = settings;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var values = new Dictionary<string, string>();
            foreach (var f in SiteSettingsService.Fields)
                values[f.Key] = await _settings.GetAsync(f.Key);

            return View(values);
        }

        [HttpPost("")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(IFormCollection form)
        {
            foreach (var f in SiteSettingsService.Fields)
            {
                var value = form[f.Key].ToString();

                if (f.Key == SiteSettingsService.ReturnDays
                    && (!int.TryParse(value, out var days) || days < 1 || days > 365))
                {
                    TempData["FlashError"] = "The return period must be a number between 1 and 365.";
                    return RedirectToAction(nameof(Index));
                }

                await _settings.SaveAsync(f.Key, value);
            }

            TempData["Flash"] = "Store information saved. It is already live on the website.";
            return RedirectToAction(nameof(Index));
        }

        // Puts one field back to its original text
        [HttpPost("Reset/{key}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reset(string key)
        {
            if (SiteSettingsService.Fields.Any(f => f.Key == key))
            {
                await _settings.SaveAsync(key, string.Empty);
                TempData["Flash"] = "Restored the original text.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
