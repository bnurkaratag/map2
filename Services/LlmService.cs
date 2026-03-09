using System.Text.Json;
using System.Net.Http;
using System.Text;

namespace map2.Services
{
    
    public class LlmService
    {
        private readonly string _apiKey = "AIzaSyCdIB7XYuUq_DRcDNvY_6r6x2VMJBnNoXo"; // Buraya API anahtarını koymalısın
        private readonly HttpClient _httpClient = new HttpClient();

        public async Task<string> GetAgentAction(string userPrompt, string contextData)
        {
            var url = "http://localhost:11434/api/generate";

            var systemInstruction = $@"Sen gelişmiş bir harita robotusun. Aşağıdaki veritabanını kullan:
            {contextData}

            KURALLAR:
            1. SADECE JSON döndür. Asla açıklama yapma.
            2. Eğer kullanıcı bir yer ismi (şehir/ilçe) söylüyorsa ve bu isim senin veritabanında YOKSA: {{""action"": ""zoom_to_location"", ""target"": ""yer_ismi""}} dön.
            3. Eğer kullanıcı veritabanındaki bir 'ALAN' veya 'NOKTA' ismini söylüyorsa (Örn: Market, Tarla): {{""action"": ""zoom_to_location"", ""target"": ""yer_ismi""}} dön.
            4. Eğer kullanıcı 'yüzölçümü', 'kaç hektar', 'kaç m2' gibi bir soru soruyorsa: {{""action"": ""chat"", ""message"": ""...hesaplanan cevap...""}} dön. (1 hektar = 10.000m2)
            5. 'alanları gizle/aç' komutları için: {{""action"": ""filter_areas"", ""visible"": true/false}} dön.
            6. Kesinlikle birim dönüştürme (hektar, km2 vb.) yapma.
            7. Kullanıcı bir alanın büyüklüğünü sorduğunda, veritabanındaki 'VERITABANI_DEGERI' neyse SADECE o rakamı söyle.
            8. Rakamı yuvarlama, kısaltma, olduğu gibi aktar.
            9. Yanıtın JSON formatında olsun: {{""action"": ""chat"", ""message"": ""...""}}";
            
            var payload = new
            {
                model = "qwen2.5:1.5b",
                prompt = $"{systemInstruction}\nKullanıcı: {userPrompt}\nCevap (SADECE JSON):",
                stream = false,
                options = new { temperature = 0.0 } // 0.0 yaparak uydurmasını tamamen engelledik
            };
            try
            {
                var response = await _httpClient.PostAsync(url,
                    new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

                var result = await response.Content.ReadAsStringAsync();

                using var doc = JsonDocument.Parse(result);
                var aiResponse = doc.RootElement.GetProperty("response").GetString();

                // Markdown temizliği
                return aiResponse?.Replace("```json", "").Replace("```", "").Trim() ?? "{}";
            }
            catch (Exception ex)
            {
                return "{\"action\": \"chat\", \"message\": \"Ollama bağlantı hatası.\"}";
            }
        }
    }
}
