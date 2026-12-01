using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using portal.Models;

namespace portal.Controllers;

public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("Admin")) return RedirectToAction("Index", "Admin");
            if (User.IsInRole("Student")) return RedirectToAction("Dashboard", "Marks");
            return RedirectToAction("Index", "Home");
        }

        // Direct users to Student Login by default, or Admin if ReturnUrl points to Admin
        if (!string.IsNullOrEmpty(returnUrl) && returnUrl.Contains("Admin", StringComparison.OrdinalIgnoreCase))
        {
            return RedirectToAction(nameof(AdminLogin), new { returnUrl });
        }

        return RedirectToAction(nameof(StudentLogin), new { returnUrl });
    }

    // ==============================================================
    // 1. STUDENT LOGIN (Exclusive to Enrolled University Students)
    // ==============================================================
    [AllowAnonymous]
    [HttpGet]
    public IActionResult StudentLogin(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("Student")) return RedirectToAction("Dashboard", "Marks");
            if (User.IsInRole("Admin")) return RedirectToAction("Index", "Admin");
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StudentLogin(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var appUser = await userManager.FindByNameAsync(model.UserName);
        if (appUser is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid student username or password.");
            return View(model);
        }

        var roles = await userManager.GetRolesAsync(appUser);
        if (!roles.Contains("Student"))
        {
            ModelState.AddModelError(string.Empty, "This account is an Administrator account. Please use the Admin Login.");
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            model.UserName,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (Url.IsLocalUrl(model.ReturnUrl))
            {
                return Redirect(model.ReturnUrl!);
            }
            return RedirectToAction("Dashboard", "Marks");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "This account is temporarily locked out due to multiple failed attempts. Please try again later.");
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Invalid student username or password.");
        return View(model);
    }

    // ==============================================================
    // 2. ADMIN LOGIN (Exclusive to University Administrators)
    // ==============================================================
    [AllowAnonymous]
    [HttpGet]
    public IActionResult AdminLogin(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("Admin")) return RedirectToAction("Index", "Admin");
            if (User.IsInRole("Student")) return RedirectToAction("Dashboard", "Marks");
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdminLogin(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var appUser = await userManager.FindByNameAsync(model.UserName);
        if (appUser is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid administrator credentials.");
            return View(model);
        }

        var roles = await userManager.GetRolesAsync(appUser);
        if (!roles.Contains("Admin"))
        {
            ModelState.AddModelError(string.Empty, "Access Denied: This login portal is restricted to authorized university administrators.");
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            model.UserName,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (Url.IsLocalUrl(model.ReturnUrl))
            {
                return Redirect(model.ReturnUrl!);
            }
            return RedirectToAction("Index", "Admin");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Administrator account locked out due to failed attempts.");
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Invalid administrator credentials.");
        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
