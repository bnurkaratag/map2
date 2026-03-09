using map2.Data;
using map2.Models;
using map2.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using AreaModel = map2.Models.Area;
using LocationModel = map2.Models.Location;

namespace map2.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly GeometryFactory _geometryFactory;
        private readonly LogService _logService;
        private readonly HttpClient _httpClient = new HttpClient();
        private readonly LlmService _llmService; // Bu satırı ekle

        public HomeController(ApplicationDbContext context, LogService logService, LlmService llmService) // llmService ekle
        {
            _context = context;
            _logService = logService;
            _llmService = llmService; // Bu satırı ekle
            _geometryFactory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        }


        public IActionResult Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var isAdmin = User.IsInRole("Admin");

            var locations = isAdmin
                ? _context.Locations.Where(x => !x.IsDeleted).ToList()
                : _context.Locations.Where(x => x.UserId == userId && !x.IsDeleted).ToList();

            var areas = isAdmin
                ? _context.Areas.Where(x => !x.IsDeleted).ToList()
                : _context.Areas.Where(x => x.UserId == userId && !x.IsDeleted).ToList();

            var locationDtos = locations.Select(l => new LocationVm
            {
                id = l.Id,
                latitude = Clean(l.Latitude),
                longitude = Clean(l.Longitude),
                name = l.Name,
                description = l.Description
            }).ToList();

            var areaDtos = areas.Select(a => new AreaVm
            {
                id = a.Id,
                name = a.Name,
                description = a.Description,
                areaInSquareMeters = Clean(a.AreaInSquareMeters ?? 0),
                coordinates = a.Geometry?.Coordinates
                    .Select(c => new XYVm { x = Clean(c.X), y = Clean(c.Y) })
                    .ToList() ?? new List<XYVm>()
            }).ToList();

            ViewBag.Areas = areaDtos;
            return View(locationDtos);
        }

        // ==================== LOCATION ====================

        [HttpGet]
        public async Task<IActionResult> GetLocation(int id)
        {
            var location = await _context.Locations.FindAsync(id);
            if (location == null || location.IsDeleted) return NotFound();

            return Json(new
            {
                id = location.Id,
                name = location.Name,
                description = location.Description,
                latitude = location.Latitude,
                longitude = location.Longitude
            });
        }

        [HttpPost]
        public async Task<IActionResult> SaveLocation([FromBody] LocationDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userEmail = User.Identity?.Name;

            try
            {
                var location = new LocationModel
                {
                    Latitude = dto.Latitude,
                    Longitude = dto.Longitude,
                    Name = dto.Name,
                    Description = dto.Description,
                    CreatedAt = DateTime.UtcNow,
                    UserId = userId!
                };

                _context.Locations.Add(location);
                await _context.SaveChangesAsync();

                _logService.Info("CreateLocation",
                    $"Yeni nokta oluşturuldu: {dto.Name}",
                    userId, userEmail, "Location", location.Id);

                return Json(new { success = true, id = location.Id });
            }
            catch (Exception ex)
            {
                _logService.Error("CreateLocation", "Nokta oluşturulurken hata", userId, userEmail, ex);
                return StatusCode(500);
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateLocation([FromBody] UpdateLocationDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userEmail = User.Identity?.Name;
            var isAdmin = User.IsInRole("Admin");

            var location = await _context.Locations.FindAsync(dto.Id);
            if (location == null || location.IsDeleted) return NotFound();
            if (!isAdmin && location.UserId != userId) return Forbid();

            location.Name = dto.Name;
            location.Description = dto.Description;
            await _context.SaveChangesAsync();

            _logService.Info("UpdateLocation",
                $"Nokta güncellendi: {dto.Name}",
                userId, userEmail, "Location", dto.Id);

            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteLocation([FromBody] int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userEmail = User.Identity?.Name;
            var isAdmin = User.IsInRole("Admin");

            var loc = await _context.Locations.FindAsync(id);
            if (loc == null) return NotFound();
            if (!isAdmin && loc.UserId != userId) return Forbid();

            loc.IsDeleted = true;
            loc.DeletedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            _logService.Info("DeleteLocation",
                $"Nokta silindi: ID={id}",
                userId, userEmail, "Location", id);

            return Json(new { success = true });
        }

        // ==================== AREA ====================

        [HttpPost]
        public async Task<IActionResult> CreateArea([FromBody] CreateAreaDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userEmail = User.Identity?.Name;

            if (dto.Coordinates == null || dto.Coordinates.Count < 3)
                return BadRequest("En az 3 nokta gerekli!");

            try
            {
                var coordinates = dto.Coordinates
                    .Select(c => new Coordinate(c.Longitude, c.Latitude))
                    .ToList();

                if (!coordinates.First().Equals2D(coordinates.Last()))
                    coordinates.Add(coordinates.First());

                var linearRing = _geometryFactory.CreateLinearRing(coordinates.ToArray());
                var polygon = _geometryFactory.CreatePolygon(linearRing);
                var areaInSqM = CalculateAreaInSquareMeters(polygon);

                var area = new AreaModel
                {
                    Name = dto.Name,
                    Description = dto.Description,
                    Geometry = polygon,
                    AreaInSquareMeters = areaInSqM,
                    CreatedAt = DateTime.UtcNow,
                    UserId = userId!
                };

                _context.Areas.Add(area);
                await _context.SaveChangesAsync();

                _logService.Info("CreateArea",
                    $"Yeni alan oluşturuldu: {dto.Name}",
                    userId, userEmail, "Area", area.Id);

                return Json(new { success = true, id = area.Id, areaInSquareMeters = areaInSqM });
            }
            catch (Exception ex)
            {
                _logService.Error("CreateArea", "Alan oluşturulurken hata", userId, userEmail, ex);
                return StatusCode(500);
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetArea(int id)
        {
            var area = await _context.Areas.FindAsync(id);
            if (area == null || area.IsDeleted) return NotFound();

            var coordinates = area.Geometry.Coordinates
                .Select(c => new { longitude = c.X, latitude = c.Y })
                .ToList();

            return Json(new
            {
                id = area.Id,
                name = area.Name,
                description = area.Description,
                coordinates,
                areaInSquareMeters = area.AreaInSquareMeters ?? 0
            });
        }

        [HttpPost]
        public async Task<IActionResult> UpdateArea([FromBody] UpdateAreaDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userEmail = User.Identity?.Name;
            var isAdmin = User.IsInRole("Admin");

            var area = await _context.Areas.FindAsync(dto.Id);
            if (area == null || area.IsDeleted) return NotFound();
            if (!isAdmin && area.UserId != userId) return Forbid();

            area.Name = dto.Name;
            area.Description = dto.Description;

            if (dto.Coordinates != null && dto.Coordinates.Count >= 3)
            {
                var coordinates = dto.Coordinates
                    .Select(c => new Coordinate(c.Longitude, c.Latitude))
                    .ToList();

                if (!coordinates.First().Equals2D(coordinates.Last()))
                    coordinates.Add(coordinates.First());

                var linearRing = _geometryFactory.CreateLinearRing(coordinates.ToArray());
                var polygon = _geometryFactory.CreatePolygon(linearRing);
                area.Geometry = polygon;
                area.AreaInSquareMeters = CalculateAreaInSquareMeters(polygon);
            }

            await _context.SaveChangesAsync();

            _logService.Info("UpdateArea",
                $"Alan güncellendi: {dto.Name}",
                userId, userEmail, "Area", dto.Id);

            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteArea([FromBody] int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userEmail = User.Identity?.Name;
            var isAdmin = User.IsInRole("Admin");

            var area = await _context.Areas.FindAsync(id);
            if (area == null) return NotFound();
            if (!isAdmin && area.UserId != userId) return Forbid();

            area.IsDeleted = true;
            area.DeletedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            _logService.Info("DeleteArea",
                $"Alan silindi: ID={id}",
                userId, userEmail, "Area", id);

            return Json(new { success = true });
        }
        [HttpPost]
        public async Task<IActionResult> AskAgent([FromBody] string userPrompt)
        {
            if (string.IsNullOrEmpty(userPrompt)) return BadRequest();

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var isAdmin = User.IsInRole("Admin");

            // RAG: Veritabanındaki verileri çek
            var areas = isAdmin ? _context.Areas.ToList() : _context.Areas.Where(a => a.UserId == userId).ToList();
            var locations = isAdmin ? _context.Locations.ToList() : _context.Locations.Where(l => l.UserId == userId).ToList();

            // Context Oluşturma
            string context = $"Bugün: {DateTime.Now:dd.MM.yyyy}\n";
            context += "Sistemdeki Kayıtlı Veriler:\n";

            foreach (var area in areas)
            {
                // Veritabanındaki değeri hiç bozmadan, olduğu gibi alıyoruz
                string rawValue = area.AreaInSquareMeters.HasValue
                    ? area.AreaInSquareMeters.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : "Değer Yok";

                context += $"- ALAN: {area.Name}, VERITABANI_DEGERI: {rawValue}, Kayıt: {area.CreatedAt:dd.MM.yyyy}\n";
            }

            foreach (var loc in locations)
            {
                context += $"- NOKTA: {loc.Name}, Koordinat: {loc.Latitude},{loc.Longitude}, Kayıt: {loc.CreatedAt:dd.MM.yyyy}\n";
            }

            // AI'ya sor
            var response = await _llmService.GetAgentAction(userPrompt, context);

            // JSON temizleme ve Deserialize
            var cleanedJson = response.Replace("```json", "").Replace("```", "").Trim();
            var decision = JsonSerializer.Deserialize<LlmAction>(cleanedJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (decision == null) return Json(new { action = "chat", message = "Anlayamadım." });

            // AI bazen 'alan' kelimesinden dolayı filter_areas sanabilir, bunu düzeltiyoruz
            if (userPrompt.Contains("kaç") || userPrompt.Contains("hektar") || userPrompt.Contains("büyüklüğü"))
            {
                decision.Action = "chat";
            }

            switch (decision.Action.ToLower())
            {
                case "zoom_to_location":
                    // Veritabanı kontrolü (Önce alanlar sonra noktalar)
                    var targetArea = areas.FirstOrDefault(a => a.Name.Equals(decision.Target, StringComparison.OrdinalIgnoreCase));
                    if (targetArea != null && targetArea.Geometry != null)
                    {
                        var center = targetArea.Geometry.Centroid;
                        return Json(new { action = "zoom_to_location", lat = center.Y, lon = center.X, message = $"{targetArea.Name} alanına odaklanılıyor." });
                    }

                    var targetLoc = locations.FirstOrDefault(l => l.Name.Equals(decision.Target, StringComparison.OrdinalIgnoreCase));
                    if (targetLoc != null)
                    {
                        return Json(new { action = "zoom_to_location", lat = targetLoc.Latitude, lon = targetLoc.Longitude, message = $"{targetLoc.Name} noktasına gidiliyor." });
                    }

                    // Dış dünya (Nominatim)
                    return await HandleNavigation(decision.Target);

                case "filter_areas":
                    return Json(new { action = "filter_areas", visible = decision.Visible, message = decision.Visible ? "Alanlar açıldı." : "Alanlar gizlendi." });

                case "chat":
                    return Json(new { action = "chat", message = decision.Message });
            }

            return Json(new { action = "chat", message = "Üzgünüm, yardımcı olamadım." });
        }
        private async Task<IActionResult> HandleNavigation(string? target)
        {
            if (string.IsNullOrEmpty(target)) return Json(new { action = "chat", message = "Nereye gitmek istediğinizi anlayamadım." });

            try
            {
                _httpClient.DefaultRequestHeaders.Clear();
                _httpClient.DefaultRequestHeaders.Add("User-Agent", "Map2AgentApp/1.0");

                var url = $"https://nominatim.openstreetmap.org/search?q={Uri.EscapeDataString(target)}&format=json&limit=1";
                var response = await _httpClient.GetStringAsync(url);
                using var doc = JsonDocument.Parse(response);

                if (doc.RootElement.GetArrayLength() > 0)
                {
                    var firstResult = doc.RootElement[0];
                    double lat = double.Parse(firstResult.GetProperty("lat").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
                    double lon = double.Parse(firstResult.GetProperty("lon").GetString()!, System.Globalization.CultureInfo.InvariantCulture);

                    return Json(new
                    {
                        action = "zoom_to_location",
                        message = $"{target.ToUpper()} konumuna gidiliyor...",
                        lat = lat,
                        lon = lon
                    });
                }
            }
            catch { }

            return Json(new { action = "chat", message = $"Üzgünüm, '{target}' konumunu haritada bulamadım." });
        }
        // ==================== HELPERS ====================

        private static double Clean(double v)
            => (double.IsNaN(v) || double.IsInfinity(v)) ? 0 : v;

        private double CalculateAreaInSquareMeters(Polygon polygon)
        {
            try
            {
                var areaInDegrees = polygon.Area;
                if (double.IsNaN(areaInDegrees) || double.IsInfinity(areaInDegrees) || areaInDegrees <= 0) return 0;
                var result = areaInDegrees * 111000 * 111000;
                return (double.IsNaN(result) || double.IsInfinity(result)) ? 0 : result;
            }
            catch { return 0; }
        }
    }

    // ==================== VIEW MODELS ====================

    public class LocationVm
    {
        public int id { get; set; }
        public double latitude { get; set; }
        public double longitude { get; set; }
        public string? name { get; set; }
        public string? description { get; set; }
    }

    public class AreaVm
    {
        public int id { get; set; }
        public string name { get; set; } = default!;
        public string? description { get; set; }
        public double areaInSquareMeters { get; set; }
        public List<XYVm> coordinates { get; set; } = new();
    }

    public class XYVm
    {
        public double x { get; set; }
        public double y { get; set; }
    }

    // ==================== DTOs ====================

    public class LocationDto
    {
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
    }

    public class UpdateLocationDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
    }

    public class CreateAreaDto
    {
        public string Name { get; set; } = default!;
        public string? Description { get; set; }
        public List<CoordinateDto> Coordinates { get; set; } = new();
    }

    public class UpdateAreaDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public string? Description { get; set; }
        public List<CoordinateDto>? Coordinates { get; set; }
    }

    public class CoordinateDto
    {
        public double Latitude { get; set; }
        public double Longitude { get; set; }
    }
    public class LlmAction
    {
        [JsonPropertyName("action")]
        public string Action { get; set; } = "";

        [JsonPropertyName("target")]
        public string? Target { get; set; }

        [JsonPropertyName("visible")]
        public bool Visible { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}