using NetTopologySuite.Geometries;

namespace map2.Models
{
    public class Area
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public string? Description { get; set; }

        public Polygon Geometry { get; set; } = default!;

        public DateTime CreatedAt { get; set; }
        public string UserId { get; set; } = default!;
        public ApplicationUser User { get; set; } = default!;

        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }

        public double? AreaInSquareMeters { get; set; }
    }
}
