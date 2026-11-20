using Cartora.Models;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Cartora.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _users;
        private readonly SignInManager<ApplicationUser> _signIn;

        public AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn)
        {
            _users = users;
            _signIn = signIn;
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
                AccountType = "Customer"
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

            return View(ToProfile(user));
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