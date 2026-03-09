using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using map2.Models;
using map2.Services;
using Microsoft.AspNetCore.Authorization;

namespace map2.Controllers
{
    
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly LogService _logService;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            LogService logService)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logService = logService;
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpPost]
        public async Task<IActionResult> Login(string email, string password)
        {
            var user = await _userManager.FindByEmailAsync(email);

            if (user == null)
            {
                _logService.Warning("Login", $"Bilinmeyen e-posta ile giriş denemesi: {email}");
                ViewBag.Error = "E-posta veya şifre hatalı.";
                return View();
            }
            if (!user.IsActive)
            {
                _logService.Warning("login", $"pasif kullanıcı ile giirş denemesi: {email}", user.Id, email);
                ViewBag.Error = "HESABINIZ PASİF DURUMDADIR. YÖNETİCİ İLE GÖRÜŞÜNN";
                return View();
            }

            var result = await _signInManager.PasswordSignInAsync(user.UserName!, password, true, false);

            if (result.Succeeded)
            {
                _logService.Info("Login", $"{email} giriş yaptı", user.Id, email);
                return RedirectToAction("Index", "Home");
            }

            _logService.Warning("Login", $"Hatalı şifre denemesi: {email}", user.Id, email);
            ViewBag.Error = "E-posta veya şifre hatalı.";
            return View();
        }

        [HttpGet]
        public IActionResult Register() => View();

        [HttpPost]
        public async Task<IActionResult> Register(string email, string password, string firstName, string lastName)
        {
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FirstName = firstName,
                LastName = lastName
            };

            var result = await _userManager.CreateAsync(user, password);

            if (result.Succeeded)
            {
                // Yeni kullanıcıya varsayılan User rolü ver
                await _userManager.AddToRoleAsync(user, "User");
                await _signInManager.SignInAsync(user, true);

                _logService.Info("Register", $"Yeni kullanıcı kaydoldu: {email}", user.Id, email);
                return RedirectToAction("Index", "Home");
            }

            ViewBag.Error = string.Join(" | ", result.Errors.Select(e => e.Description));
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var email = User.Identity?.Name;

            _logService.Info("Logout", $"{email} çıkış yaptı", userId, email);

            await _signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }
    }
}