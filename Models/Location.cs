namespace map2.Models
{
    // Location: Harita üstünde kullanıcıların oluşturduğu nokta bilgisini tutan model
    public class Location
    {
        // Primary key (EF Core otomatik Id üzerinden tanır)
        public int Id { get; set; }

        // Noktanın enlem değeri (Latitude)
        public double Latitude { get; set; }

        // Noktanın boylam değeri (Longitude)
        public double Longitude { get; set; }

        // Noktanın oluşturulma tarihi (genelde UTC tutulması iyi olur)
        public DateTime CreatedAt { get; set; }

        // Nokta için açıklama (nullable - boş olabilir)
        public string? Description { get; set; }

        // Nokta adı (nullable - boş olabilir)
        public string? Name { get; set; }

        // Bu noktayı oluşturan kullanıcının Identity user Id değeri
        // default! => null olmayacağını (sonradan set edileceğini) bildiriyoruz
        public string UserId { get; set; } = default!;

        // Navigation property: Location -> ApplicationUser ilişkisi
        // EF Core ilişkiyi UserId üzerinden kurar
        public ApplicationUser User { get; set; } = default!;

        // Soft delete (veritabanından silmek yerine işaretlemek)
        public bool IsDeleted { get; set; } = false;

        // Soft delete atılınca silinme zamanı
        public DateTime? DeletedAt { get; set; }
        //llmin urettigi
        public string? AiDescription { get; set; }

    }
}
