using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventPlatform.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Dashboard");
        return View();
    }

    public IActionResult Error() => View();

    public IActionResult Status(int code)
    {
        ViewBag.Code = code;
        Response.StatusCode = code;
        return View();
    }
}
