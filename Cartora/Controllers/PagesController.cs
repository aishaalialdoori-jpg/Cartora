using Microsoft.AspNetCore.Mvc;

namespace Cartora.Controllers
{
    public class PagesController : Controller
    {
        [HttpGet("shipping")] public IActionResult Shipping() => View();
        [HttpGet("returns")] public IActionResult Returns() => View();
        [HttpGet("privacy")] public IActionResult Privacy() => View();
        [HttpGet("terms")] public IActionResult Terms() => View();
        [HttpGet("faq")] public IActionResult Faq() => View();
        [HttpGet("contact")] public IActionResult Contact() => View();
    }
}