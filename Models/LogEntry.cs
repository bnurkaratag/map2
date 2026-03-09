namespace map2.Models
{
    public class LogEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string Level { get; set; } = default!;        // Info, Warning, Error
        public string Action { get; set; } = default!;       // Login, CreateLocation, vs.
        public string? UserId { get; set; }
        public string? UserEmail { get; set; }
        public string? Message { get; set; }
                         
        public string? IpAddress { get; set; }
        public string? EntityType { get; set; }              // Location, Area, User
        public int? EntityId { get; set; }
    }
}