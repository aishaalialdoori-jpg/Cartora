using Cartora.Data;
using Cartora.Models;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _users;
        private readonly SignInManager<ApplicationUser> _signIn;
        private readonly CartoraDbContext _db;

        public AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, CartoraDbContext db)
        {
            _users = users;
            _signIn = signIn;
            _db = db;
        }

        // ---------------------------------------------------------------
        // REGISTER
        // ---------------------------------------------------------------
        [HttpGet]
        public IActionResult Register(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction(nameof(MyAccount));

            return View(new RegisterViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            var accountType = model.AccountType is "BusinessBuyer" or "Seller" ? model.AccountType : "Customer";
            if (accountType != "Customer" && string.IsNullOrWhiteSpace(model.BusinessName))
                ModelState.AddModelError(nameof(model.BusinessName), "Please enter your business name.");

            if (!ModelState.IsValid) return View(model);

            var email = model.Email.Trim();

            if (await _users.FindByEmailAsync(email) != null)
            {
                ModelState.AddModelError(string.Empty, "An account with this email already exists. Try logging in instead.");
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = email,          // we log in with the email address
                Email = email,
                FullName = model.FullName.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim(),
                // BusinessBuyer or Seller is only a request: the store approves it in the admin area
                AccountType = accountType,
                BusinessName = accountType == "Customer" ? null : model.BusinessName?.Trim(),
                TaxRegistrationNumber = accountType == "Customer" || string.IsNullOrWhiteSpace(model.TaxRegistrationNumber)
                    ? null : model.TaxRegistrationNumber.Trim()
            };

            var result = await _users.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }

            await _users.AddToRoleAsync(user, "Customer");
            await _signIn.SignInAsync(user, isPersistent: false);

            if (accountType != "Customer")
                TempData["Saved"] = "Your account was created. We will review your business details and email you when it is approved. Until then you can shop as a normal customer.";

            return RedirectToLocal(model.ReturnUrl);
        }

        // ---------------------------------------------------------------
        // LOGIN / LOGOUT
        // ---------------------------------------------------------------
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction(nameof(MyAccount));

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var email = model.Email.Trim();

            // lockoutOnFailure: after several wrong passwords the account pauses for a few minutes
            var result = await _signIn.PasswordSignInAsync(email, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                // Admins who didn't come from a specific page go straight to the admin area
                if (string.IsNullOrEmpty(model.ReturnUrl))
                {
                    var user = await _users.FindByEmailAsync(email);
                    if (user != null && await _users.IsInRoleAsync(user, "Admin"))
                        return Redirect("/Admin");
                }
                return RedirectToLocal(model.ReturnUrl);
            }

            if (result.IsLockedOut)
                ModelState.AddModelError(string.Empty, "Too many failed attempts. Please try again in a few minutes.");
            else
                ModelState.AddModelError(string.Empty, "Incorrect email or password.");

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signIn.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        public IActionResult AccessDenied()
        {
            return View();
        }

        // ---------------------------------------------------------------
        // MY ACCOUNT
        // ---------------------------------------------------------------
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> MyAccount()
        {
            var user = await _users.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            var profile = ToProfile(user);
            profile.SellRequests = await MySellRequestsAsync(user.Id);
            return View(profile);
        }

        // Only requests sent while logged in to THIS account (never matched by email, so nobody can read
        // someone else's request by registering with their email address)
        private async Task<List<SellRequest>> MySellRequestsAsync(string userId)
        {
            return await _db.SellRequests.AsNoTracking()
                .Where(r => r.ApplicationUserId == userId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MyAccount(ProfileViewModel model)
        {
            var user = await _users.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            if (!ModelState.IsValid)
            {
                // Put the read-only details back so the page still shows them
                model.Email = user.Email ?? string.Empty;
                model.AccountType = user.AccountType;
                model.MemberSince = user.CreatedAt;
                model.SellRequests = await MySellRequestsAsync(user.Id);
                return View(model);
            }

            user.FullName = model.FullName.Trim();
            user.PhoneNumber = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim();
            await _users.UpdateAsync(user);

            // Rebuilds the login badge so the header shows the new name straight away
            await _signIn.RefreshSignInAsync(user);

            TempData["Saved"] = "Your details were saved.";
            return RedirectToAction(nameof(MyAccount));
        }

        [Authorize]
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View(new ChangePasswordViewModel());
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _users.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            var result = await _users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }

            await _signIn.RefreshSignInAsync(user);
            TempData["Saved"] = "Your password was changed.";
            return RedirectToAction(nameof(MyAccount));
        }

        // ---------------------------------------------------------------
        // helpers
        // ---------------------------------------------------------------
        private static ProfileViewModel ToProfile(ApplicationUser user) => new()
        {
            FullName = user.FullName,
            Phone = user.PhoneNumber,
            Email = user.Email ?? string.Empty,
            AccountType = user.AccountType,
            MemberSince = user.CreatedAt
        };

        // Only ever go to a page on OUR site (blocks "open redirect" tricks)
        private IActionResult RedirectToLocal(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            return RedirectToAction("Index", "Home");
        }
    }
}