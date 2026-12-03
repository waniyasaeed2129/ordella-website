using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ordella_deliverable2.Models;

namespace Ordella_deliverable2.Controllers;

/// <summary>
/// Seller accounts (ASP.NET Core Identity). Customers never need an account: they shop as guests.
/// Any number of sellers can register; Identity enforces a unique email (RequireUniqueEmail).
/// </summary>
public class AccountController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn, ILogger<AccountController> logger) : Controller
{
    public const string SellerRole = "Seller";

    [HttpGet]
    public IActionResult Register() =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Dashboard") : View(new RegisterViewModel());

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = new IdentityUser { UserName = model.Email.Trim(), Email = model.Email.Trim() };
        var result = await users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(e.Code is "DuplicateUserName" or "DuplicateEmail" ? nameof(model.Email) : "",
                    e.Code is "DuplicateUserName" or "DuplicateEmail" ? "An account with this email already exists. Try signing in." : e.Description);
            return View(model);
        }
        await users.AddToRoleAsync(user, SellerRole);
        await users.AddClaimAsync(user, new Claim("full_name", model.FullName.Trim()));
        await signIn.SignInAsync(user, isPersistent: false);
        logger.LogInformation("New seller account created ({UserId})", user.Id);
        return RedirectToAction("Onboarding", "Dashboard");
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return View(model);
        var result = await signIn.PasswordSignInAsync(model.Email.Trim(), model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            ModelState.AddModelError("", "Too many failed attempts. Please wait 10 minutes and try again.");
            return View(model);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "The email or password is incorrect.");
            return View(model);
        }
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        var user = await users.FindByEmailAsync(model.Email.Trim());
        return user is not null && await users.IsInRoleAsync(user, SellerRole)
            ? RedirectToAction("Index", "Dashboard")
            : RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        TempData["Success"] = "You have been signed out.";
        return RedirectToAction("Index", "Home");
    }

    public IActionResult AccessDenied() => View();
}
