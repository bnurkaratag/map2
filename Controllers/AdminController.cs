using map2.Data;
using map2.Models;
using map2.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace map2.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;
        private readonly ElasticsearchService _elastic;
        private readonly LogService _logService;

        public AdminController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext context,
            ElasticsearchService elastic,
            LogService logService)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
            _elastic = elastic;
            _logService = logService;
        }

        
        public async Task<IActionResult> Index()
        {
            var users = _userManager.Users.ToList();
            var userDtos = new List<AdminUserVm>();

            foreach (var u in users)
            {
                var roles = await _userManager.GetRolesAsync(u);
                var locationCount = await _context.Locations.CountAsync(l => l.UserId == u.Id && !l.IsDeleted);
                var areaCount = await _context.Areas.CountAsync(a => a.UserId == u.Id && !a.IsDeleted);

                userDtos.Add(new AdminUserVm
                {
                    Id = u.Id,
                    Email = u.Email ?? "",
                    FirstName = u.FirstName,
                    LastName = u.LastName,
                    IsActive=u.IsActive,
                    Roles = roles.ToList(),
                    LocationCount = locationCount,
                    AreaCount = areaCount
                });
            }

            return View(userDtos);
        }

        // Kullanıcıya rol ata
        [HttpPost]
        public async Task<IActionResult> SetRole([FromBody] SetRoleDto dto)
        {
            var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var adminEmail = User.Identity?.Name;

            var user = await _userManager.FindByIdAsync(dto.UserId);
            if (user == null) return NotFound();

            if (user.Id == adminId)
                return BadRequest(new { success = false, message = "Kendi rolünüzü değiştiremezsiniz." });

            var currentRoles = await _userManager.GetRolesAsync(user);
            await _userManager.RemoveFromRolesAsync(user, currentRoles);

            if (!await _roleManager.RoleExistsAsync(dto.Role))
                await _roleManager.CreateAsync(new IdentityRole(dto.Role));

            await _userManager.AddToRoleAsync(user, dto.Role);

            _logService.Info("RoleChanged",
                $"{user.Email} kullanıcısına {dto.Role} rolü atandı",
                adminId, adminEmail, "User");

            return Json(new { success = true });
        }

        // Kullanıcı sil
        [HttpPost]
        public async Task<IActionResult> DeleteUser([FromBody] string userId)
        {
            var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var adminEmail = User.Identity?.Name;

            if (userId == adminId)
                return BadRequest(new { success = false, message = "Kendinizi silemezsiniz." });

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            // Kullanıcının tüm verilerini soft delete yap
            var locations = _context.Locations.Where(l => l.UserId == userId);
            await locations.ForEachAsync(l => { l.IsDeleted = true; l.DeletedAt = DateTime.UtcNow; });

            var areas = _context.Areas.Where(a => a.UserId == userId);
            await areas.ForEachAsync(a => { a.IsDeleted = true; a.DeletedAt = DateTime.UtcNow; });

            await _context.SaveChangesAsync();
            await _userManager.DeleteAsync(user);

            _logService.Warning("UserDeleted",
                $"{user.Email} kullanıcısı silindi",
                adminId, adminEmail);

            return Json(new { success = true });
        }
        //pasif/aktif yapma 
        [HttpPost]
        public async Task<IActionResult> SetActive([FromBody] SetActiveDto dto)
        {
            var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            var user = await _userManager.FindByIdAsync(dto.UserId);
            if (user == null) return NotFound();

            // Adminin kendi hesabını pasif yapmasını engelleyin
            if (user.Id == adminId && !dto.IsActive)
                return BadRequest(new { success = false, message = "Kendi hesabınızı pasif yapamazsınız." });

            user.IsActive = dto.IsActive;

            // Opsiyonel: Pasif edilme tarihini kaydedebilirsiniz
            if (!dto.IsActive)
            {
                user.DeactivateAt = DateTime.UtcNow;
                user.DeactiviatedByUserId = adminId;
            }

            var result = await _userManager.UpdateAsync(user);
            if (result.Succeeded)
            {
                _logService.Info("UserStatusChanged",
                    $"{user.Email} kullanıcısı {(dto.IsActive ? "aktif" : "pasif")} yapıldı",
                    adminId, User.Identity?.Name);

                return Json(new { success = true });
            }

            return BadRequest(new { success = false, message = "Güncelleme sırasında hata oluştu." });
        }
        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserDto dto)
        {
            var adminId = _userManager.GetUserId(User);

            var user = new ApplicationUser
            {
                UserName = dto.Email,
                Email = dto.Email,
                FirstName = dto.FirstName,
                LastName = dto.LastName,
                IsActive = true // Admin eklediği için direkt aktif olsun
            };

            var result = await _userManager.CreateAsync(user, dto.Password);

            if (result.Succeeded)
            {
                // Varsayılan olarak User rolü ver
                await _userManager.AddToRoleAsync(user, "User");

                _logService.Info("UserCreatedByAdmin",
                    $"{user.Email} kullanıcısı admin tarafından oluşturuldu.",
                    adminId, User.Identity?.Name);

                return Json(new { success = true });
            }

            var error = string.Join(", ", result.Errors.Select(e => e.Description));
            return Json(new { success = false, message = error });
        }

        // DTO Sınıfı
        public class CreateUserDto
        {
            public string Email { get; set; } = default!;
            public string Password { get; set; } = default!;
            public string FirstName { get; set; } = default!;
            public string LastName { get; set; } = default!;
        }

        //  Tüm loglar (filtreli)
        // Parametre adını logAction yaptık ki MVC'nin kendi "action" kelimesiyle çakışmasın

        public async Task<IActionResult> Logs(string level, string logAction)
        {
            // Sayfa yenilendiğinde seçtiğiniz filtrenin ekranda kalması için:
            ViewBag.Level = level;
            ViewBag.LogAction = logAction;

            // _elasticsearchService yerine _elastic kullandık
            var logs = await _elastic.GetRecentLogsAsync(200, level, logAction);
            return View(logs);
        }

        // GET: /Admin/UserLogs?userId=xxx
        public async Task<IActionResult> UserLogs(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            var logs = await _elastic.GetLogsByUserAsync(userId);
            ViewBag.TargetUser = $"{user.FirstName} {user.LastName} ({user.Email})";
            return View(logs);
        }
    }

    // ==================== VIEW MODELS ====================

    public class AdminUserVm
    {
        public string Id { get; set; } = default!;
        public string Email { get; set; } = default!;
        public string FirstName { get; set; } = default!;
        public string LastName { get; set; } = default!;
        public List<string> Roles { get; set; } = new();
        public int LocationCount { get; set; }
        public int AreaCount { get; set; }
        public bool IsActive { get; set; }
    }

    public class SetRoleDto
    {
        public string UserId { get; set; } = default!;
        public string Role { get; set; } = default!;
    }
    
    public class SetActiveDto
    {
        public string UserId { get; set; } = default!;
        public bool IsActive { get; set; }
    }
}