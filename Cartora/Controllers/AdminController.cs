using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cartora.Controllers
{
    // Only users in the "Admin" role can open anything in this controller.
    // Everyone else is sent to the login page (not logged in)
    // or the "Access denied" page (logged in, but not an admin).
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}