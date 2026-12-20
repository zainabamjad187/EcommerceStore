

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using EcommerceStore.Data;
using EcommerceStore.Models;

namespace EcommerceStore.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly PasswordHasher<User> _passwordHasher;

        public AccountController(ApplicationDbContext context)
        {
            _context = context;
            _passwordHasher = new PasswordHasher<User>();
        }

        private int? GetLoggedInUserId()
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (int.TryParse(id, out int userId))
                return userId;

            return null;
        }

        // REGISTER
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(
            string fullName, string email,
            string password, string phone)
        {
            fullName = fullName?.Trim() ?? "";
            email = email?.Trim().ToLowerInvariant() ?? "";

            if (string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Please fill all required fields.";
                return View();
            }

            if (fullName.Length > 100 ||
                !new EmailAddressAttribute().IsValid(email))
            {
                ViewBag.Error = "Please enter valid name and email.";
                return View();
            }

            if (password.Length < 8)
            {
                ViewBag.Error = "Password must contain at least 8 characters.";
                return View();
            }

            bool exists = await _context.Users
                .AnyAsync(u => u.Email == email);

            if (exists)
            {
                ViewBag.Error = "Email already exists.";
                return View();
            }

            var user = new User
            {
                FullName = fullName,
                Email = email,
                Phone = phone?.Trim() ?? "",
                Role = "Customer",
                CreatedAt = DateTime.Now
            };

            user.PasswordHash =
                _passwordHasher.HashPassword(user, password);

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Registration successful. Please login.";

            return RedirectToAction("Login");
        }

        // LOGIN
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            string email, string password)
        {
            email = email?.Trim().ToLowerInvariant() ?? "";

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Please enter email and password.";
                return View();
            }

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == email);

            if (user == null)
            {
                ViewBag.Error = "Invalid email or password.";
                return View();
            }

            var result = _passwordHasher.VerifyHashedPassword(
                user, user.PasswordHash, password);

            if (result == PasswordVerificationResult.Failed)
            {
                ViewBag.Error = "Invalid email or password.";
                return View();
            }

            // Upgrade password hash if required
            if (result == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash =
                    _passwordHasher.HashPassword(user, password);

                await _context.SaveChangesAsync();
            }

            // Create authenticated user identity
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role)
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal);

            // Keep session values for existing project functionality
            HttpContext.Session.SetInt32("UserId", user.UserId);
            HttpContext.Session.SetString("UserName", user.FullName);
            HttpContext.Session.SetString("UserRole", user.Role);

            return RedirectToAction("Index", "Home");
        }

        // MY PROFILE
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            int? userId = GetLoggedInUserId();

            if (userId == null)
                return RedirectToAction("Login");

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.UserId == userId.Value);

            if (user == null)
                return NotFound();

            return View(user);
        }

        // EDIT PROFILE
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> EditProfile()
        {
            int? userId = GetLoggedInUserId();

            if (userId == null)
                return RedirectToAction("Login");

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.UserId == userId.Value);

            if (user == null)
                return NotFound();

            return View(user);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(
            string fullName, string email, string phone)
        {
            int? userId = GetLoggedInUserId();

            if (userId == null)
                return RedirectToAction("Login");

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.UserId == userId.Value);

            if (user == null)
                return NotFound();

            fullName = fullName?.Trim() ?? "";
            email = email?.Trim().ToLowerInvariant() ?? "";

            if (string.IsNullOrWhiteSpace(fullName) ||
                fullName.Length > 100 ||
                !new EmailAddressAttribute().IsValid(email))
            {
                ViewBag.Error = "Please enter a valid name and email.";
                user.FullName = fullName;
                user.Email = email;
                user.Phone = phone ?? "";
                return View(user);
            }

            bool emailExists = await _context.Users.AnyAsync(
                u => u.Email == email && u.UserId != userId.Value);

            if (emailExists)
            {
                ViewBag.Error = "This email is already registered.";
                user.FullName = fullName;
                user.Email = email;
                user.Phone = phone ?? "";
                return View(user);
            }

            user.FullName = fullName;
            user.Email = email;
            user.Phone = phone?.Trim() ?? "";

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("UserName", user.FullName);

            // Refresh the authenticated cookie claims
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role)
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));

            TempData["Success"] = "Profile updated successfully!";

            return RedirectToAction("Profile");
        }

        // CHANGE PASSWORD PAGE
        [Authorize]
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View();
        }

        // UPDATE PASSWORD
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(
            string currentPassword,
            string newPassword,
            string confirmPassword)
        {
            int? userId = GetLoggedInUserId();

            if (userId == null)
                return RedirectToAction("Login");

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.UserId == userId.Value);

            if (user == null)
                return NotFound();

            if (string.IsNullOrWhiteSpace(currentPassword) ||
                string.IsNullOrWhiteSpace(newPassword) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                ViewBag.Error = "Please fill all fields.";
                return View();
            }

            var result = _passwordHasher.VerifyHashedPassword(
                user, user.PasswordHash, currentPassword);

            if (result == PasswordVerificationResult.Failed)
            {
                ViewBag.Error = "Current password is incorrect.";
                return View();
            }

            if (newPassword.Length < 8)
            {
                ViewBag.Error = "Password must contain at least 8 characters.";
                return View();
            }

            if (newPassword != confirmPassword)
            {
                ViewBag.Error = "Passwords do not match.";
                return View();
            }

            user.PasswordHash =
                _passwordHasher.HashPassword(user, newPassword);

            await _context.SaveChangesAsync();

            // Require login again after password change
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            HttpContext.Session.Clear();

            TempData["Success"] =
                "Password changed successfully. Please login again.";

            return RedirectToAction("Login");
        }

        // ACCESS DENIED
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // LOGOUT
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            HttpContext.Session.Clear();

            return RedirectToAction("Login");
        }
    }
}
