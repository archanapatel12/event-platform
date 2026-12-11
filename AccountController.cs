using System.Security.Claims;
using EventPlatform.Data;
using EventPlatform.Models;
using EventPlatform.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<Organization> _hasher;
    private readonly FileStorage _files;

    public AccountController(AppDbContext db, IPasswordHasher<Organization> hasher, FileStorage files)
    {
        _db = db;
        _hasher = hasher;
        _files = files;
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Dashboard");
        return View(new RegisterVm());
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        vm.Email = (vm.Email ?? "").Trim().ToLowerInvariant();

        if (await _db.Organizations.AnyAsync(o => o.Email == vm.Email))
            ModelState.AddModelError(nameof(vm.Email), "An account with this email already exists.");

        if (!ModelState.IsValid) return View(vm);

        var logo = await _files.SaveImageAsync(vm.Logo);
        if (logo.Error != null)
        {
            ModelState.AddModelError(nameof(vm.Logo), logo.Error);
            return View(vm);
        }

        var org = new Organization
        {
            Name = vm.Name.Trim(),
            Email = vm.Email,
            Phone = vm.Phone.Trim(),
            Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim(),
            LogoPath = logo.Path
        };
        org.PasswordHash = _hasher.HashPassword(org, vm.Password);

        _db.Organizations.Add(org);
        await _db.SaveChangesAsync();

        await SignInAsync(org);
        TempData["Success"] = "Welcome! Your organization account is ready. Create your first event.";
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Dashboard");
        return View(new LoginVm { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var email = vm.Email.Trim().ToLowerInvariant();
        var org = await _db.Organizations.FirstOrDefaultAsync(o => o.Email == email);

        // Same message for "no such user" and "wrong password" so accounts can't be enumerated.
        if (org == null || _hasher.VerifyHashedPassword(org, org.PasswordHash, vm.Password) == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("", "Invalid email or password.");
            return View(vm);
        }

        if (!org.IsActive)
        {
            ModelState.AddModelError("", "This organization account has been deactivated.");
            return View(vm);
        }

        await SignInAsync(org);

        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
            return LocalRedirect(vm.ReturnUrl);
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    private async Task SignInAsync(Organization org)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, org.Id.ToString()),
            new(ClaimTypes.Name, org.Name),
            new(ClaimTypes.Email, org.Email)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });
    }
}
