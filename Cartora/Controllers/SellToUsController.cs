using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Cartora.Data;
using Cartora.Models;
using Cartora.Services;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Cartora.Controllers
{
    // Part 15 (C2B): anyone can offer an item to the store.
    public class SellToUsController : Controller
    {
        private const int MaxPhotos = 4;
        private const long UploadLimit = 20_000_000;

        private readonly CartoraDbContext _db;
        private readonly ImageStorage _images;
        private readonly EmailService _email;
        private readonly StoreSettings _store;
        private readonly UserManager<ApplicationUser> _users;

        public SellToUsController(CartoraDbContext db, ImageStorage images, EmailService email,
                                  IOptions<StoreSettings> store, UserManager<ApplicationUser> users)
        {
            _db = db;
            _images = images;
            _email = email;
            _store = store.Value;
            _users = users;
        }

        [HttpGet("/sell-to-us")]
        public async Task<IActionResult> Index()
        {
            var vm = new SellRequestFormViewModel();
            if (User.Identity?.IsAuthenticated == true)
            {
                var user = await _users.GetUserAsync(User);
                if (user != null)
                {
                    vm.FullName = user.FullName;
                    vm.Email = user.Email ?? string.Empty;
                    vm.Phone = user.PhoneNumber ?? string.Empty;
                }
            }
            return View(vm);
        }

        [HttpPost("/sell-to-us")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("checkout")]
        [RequestSizeLimit(UploadLimit)]
        [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
        public async Task<IActionResult> Index(SellRequestFormViewModel vm)
        {
            if (!Regex.IsMatch(vm.Phone ?? string.Empty, @"^[0-9+()\-\s]{6,30}$"))
                ModelState.AddModelError(nameof(vm.Phone), "Please enter a valid phone number.");

            var good = new List<(IFormFile File, string Ext)>();
            var files = (vm.Photos ?? new List<IFormFile>()).Where(f => f != null && f.Length > 0).ToList();
            if (files.Count > MaxPhotos)
            {
                ModelState.AddModelError(nameof(vm.Photos), $"Please add up to {MaxPhotos} photos.");
            }
            else
            {
                foreach (var file in files)
                {
                    var (ext, error) = await _images.InspectAsync(file);
                    if (error != null) ModelState.AddModelError(nameof(vm.Photos), error);
                    else good.Add((file, ext!));
                }
            }

            if (!ModelState.IsValid) return View(vm);

            var paths = new List<string>();
            foreach (var (file, ext) in good)
                paths.Add(await _images.SaveAsync(file, ext, "sell-requests", "item"));

            var request = new SellRequest
            {
                ApplicationUserId = _users.GetUserId(User),
                FullName = vm.FullName.Trim(),
                Email = vm.Email.Trim(),
                Phone = vm.Phone.Trim(),
                ItemName = vm.ItemName.Trim(),
                Brand = string.IsNullOrWhiteSpace(vm.Brand) ? null : vm.Brand.Trim(),
                Condition = vm.Condition,
                Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim(),
                AskingPrice = vm.AskingPrice,
                PhotoPaths = paths.Count == 0 ? null : string.Join(";", paths),
                Status = SellRequestStatus.New,
                CreatedAt = DateTime.UtcNow
            };

            _db.SellRequests.Add(request);
            await _db.SaveChangesAsync();

            // Tell the store, and confirm to the customer
            if (!string.IsNullOrWhiteSpace(_store.ContactEmail))
            {
                _email.QueueMessage(_store.ContactEmail, _store.StoreName, $"New sell-to-us request: {request.ItemName}",
                    "New sell-to-us request",
                    $"{request.FullName} ({request.Email}, {request.Phone}) wants to sell: {request.ItemName}.\nOpen the admin area, Sell to us requests, to reply.");
            }
            _email.QueueMessage(request.Email, request.FullName, $"We received your request: {request.ItemName}",
                "We received your request",
                $"Thank you, {request.FullName.Split(' ')[0]}. We will review {request.ItemName} and email you an offer or an answer soon.");

            return RedirectToAction(nameof(Thanks));
        }

        [HttpGet("/sell-to-us/thanks")]
        public IActionResult Thanks() => View();
    }
}
