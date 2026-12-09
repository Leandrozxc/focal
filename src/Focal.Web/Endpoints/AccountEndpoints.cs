using Focal.Web.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Focal.Web.Endpoints;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/account");

        group.MapPost("/perform-login", async (
            HttpContext httpContext,
            [FromServices] UserManager<ApplicationUser> userManager,
            [FromServices] SignInManager<ApplicationUser> signInManager,
            [FromForm] string email,
            [FromForm] string password,
            [FromForm] bool rememberMe = false,
            [FromForm] string? returnUrl = null) =>
        {
            var trimmedEmail = (email ?? string.Empty).Trim();
            var emailParam = string.IsNullOrWhiteSpace(trimmedEmail) ? "" : "&email=" + Uri.EscapeDataString(trimmedEmail);
            var returnParam = IsSafeLocalUrl(returnUrl) ? "&returnUrl=" + Uri.EscapeDataString(returnUrl!) : "";

            if (string.IsNullOrWhiteSpace(trimmedEmail) || string.IsNullOrWhiteSpace(password))
            {
                return Results.Redirect("/account/login?error=" + Uri.EscapeDataString("Please enter both email and password.") + emailParam + returnParam);
            }

            var user = await userManager.FindByEmailAsync(trimmedEmail) ?? await userManager.FindByNameAsync(trimmedEmail);
            if (user is null)
            {
                return Results.Redirect("/account/login?error=" + Uri.EscapeDataString("Invalid email or password.") + emailParam + returnParam);
            }

            var result = await signInManager.PasswordSignInAsync(
                user,
                password,
                isPersistent: rememberMe,
                lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                return Results.Redirect("/account/login?error=" + Uri.EscapeDataString("Too many failed sign-in attempts. Please wait 5 minutes and try again.") + emailParam + returnParam);
            }

            if (!result.Succeeded)
            {
                return Results.Redirect("/account/login?error=" + Uri.EscapeDataString("Invalid email or password.") + emailParam + returnParam);
            }

            var target = IsSafeLocalUrl(returnUrl) ? returnUrl! : "/";

            return Results.Redirect(target);
        });

        group.MapPost("/perform-register", async (
            [FromServices] UserManager<ApplicationUser> userManager,
            [FromServices] SignInManager<ApplicationUser> signInManager,
            [FromForm] string email,
            [FromForm] string password,
            [FromForm] string confirmPassword) =>
        {
            var trimmedEmail = (email ?? string.Empty).Trim();
            var emailParam = string.IsNullOrWhiteSpace(trimmedEmail) ? "" : "&email=" + Uri.EscapeDataString(trimmedEmail);

            if (string.IsNullOrWhiteSpace(trimmedEmail) || string.IsNullOrWhiteSpace(password))
            {
                return Results.Redirect("/account/register?error=" + Uri.EscapeDataString("Email and password are required.") + emailParam);
            }

            if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
            {
                return Results.Redirect("/account/register?error=" + Uri.EscapeDataString("Passwords do not match.") + emailParam);
            }

            var user = new ApplicationUser
            {
                UserName = trimmedEmail,
                Email = trimmedEmail,
                HasCompletedOnboarding = false,
                CreatedAtUtc = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var message = string.Join(" ", createResult.Errors.Select(e => e.Description));
                return Results.Redirect("/account/register?error=" + Uri.EscapeDataString(message) + emailParam);
            }

            await signInManager.SignInAsync(user, isPersistent: true);
            return Results.Redirect("/onboarding");
        });

        group.MapPost("/perform-logout", async (
            [FromServices] SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Redirect("/account/login");
        });

        return endpoints;
    }

    public static bool IsSafeLocalUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!url.StartsWith('/')) return false;
        if (url.StartsWith("//", StringComparison.Ordinal) || url.StartsWith("/\\", StringComparison.Ordinal)) return false;
        return Uri.IsWellFormedUriString(url, UriKind.Relative);
    }
}
