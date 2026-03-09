using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Elastic.Transport;
using map2.Models;

namespace map2.Services
{
    public class ElasticsearchService
    {
        private readonly ElasticsearchClient _client;
        private const string IndexName = "map_logs";

        public ElasticsearchService(IConfiguration config)
        {
            Console.WriteLine("🔄 ElasticsearchService başlatılıyor...");

            var uri = config["Elasticsearch:Uri"] ?? "https://localhost:9200";
            var user = config["Elasticsearch:User"] ?? "elastic";
            var password = config["Elasticsearch:Password"] ?? "elastic123";

            var settings = new ElasticsearchClientSettings(new Uri(uri))
                .Authentication(new BasicAuthentication(user, password)) // <--- EKSİK OLAN VE 401 VERDİREN SATIR BU
                .DefaultIndex(IndexName)
                .ServerCertificateValidationCallback((o, cert, chain, errors) => true);
                

            _client = new ElasticsearchClient(settings);

            // async olmayan constructor'da Task.Run ile çalıştır
            Task.Run(async () =>
            {
                try
                {
                    var exists = await _client.Indices.ExistsAsync(IndexName);
                    Console.WriteLine($"🔄 Index exists HTTP kodu: {exists.ApiCallDetails.HttpStatusCode}");

                    if (exists.ApiCallDetails.HttpStatusCode == 404)
                    {
                        await _client.Indices.CreateAsync(IndexName);
                        Console.WriteLine("🔄 Index oluşturuldu.");
                    }

                    Console.WriteLine("✅ Elasticsearch bağlantısı başarılı!");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Elasticsearch hatası: {ex.Message}");
                    Console.WriteLine($"❌ Inner exception: {ex.InnerException?.Message}");
                }
            }).Wait();
        }

        public async Task IndexLogAsync(LogEntry log)
        {
            try
            {
                var request = new IndexRequest<LogEntry>(log, IndexName, log.Id);
                var response = await _client.IndexAsync(request);
                Console.WriteLine($"✅ Log ES'e yazıldı: {log.Action}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Log yazma hatası: {ex.Message}");
            }
        }

        public async Task<List<LogEntry>> GetRecentLogsAsync(int size = 200, string? level = null, string? action = null)
        {
            try
            {
                Console.WriteLine($"🔍 ES Araması Başlıyor... Level: {level}, Action: {action}");

                // Filtreleri hazırla
                var filters = new List<Query>();

                if (!string.IsNullOrEmpty(level))
                    filters.Add(new TermQuery(new Field("level.keyword")) { Value = level }); // .keyword eklendi!

                if (!string.IsNullOrEmpty(action))
                    filters.Add(new TermQuery(new Field("action.keyword")) { Value = action }); // .keyword eklendi!

                // Query'yi oluştur
                Query query = filters.Any()
                    ? new BoolQuery { Filter = filters }
                    : new MatchAllQuery();

                var request = new SearchRequest<LogEntry>(IndexName)
                {
                    Size = size,
                    // SORUN YARATABİLECEK KISIM BURASIYDI: Timestamp sıralamasını şimdilik basit tutuyoruz
                    Sort = new List<SortOptions>
            {
                SortOptions.Field(Infer.Field<LogEntry>(f => f.Timestamp), new FieldSort { Order = SortOrder.Desc })
            },
                    Query = query
                };

                var response = await _client.SearchAsync<LogEntry>(request);

                if (!response.IsValidResponse)
                {
                    Console.WriteLine($"❌ ES Arama Hatası: {response.ElasticsearchServerError?.Error?.Reason}");
                    Console.WriteLine($"❌ ES Arama Detayı: {response.DebugInformation}");
                    return new List<LogEntry>();
                }

                Console.WriteLine($"✅ ES Arama Başarılı! {response.Documents.Count} kayıt bulundu.");
                return response.Documents.ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Log okuma kritik hatası: {ex.Message}");
                return new List<LogEntry>();
            }
        }

        public async Task<List<LogEntry>> GetLogsByUserAsync(string userId, int size = 100)
        {
            try
            {
                var request = new SearchRequest<LogEntry>(IndexName)
                {
                    Size = size,
                    Sort = new List<SortOptions>
                    {
                        SortOptions.Field(Infer.Field<LogEntry>(f => f.Timestamp),
                            new FieldSort { Order = SortOrder.Desc })
                    },
                    Query = new TermQuery(Infer.Field<LogEntry>(f => f.UserId)) { Value = userId }
                };

                var response = await _client.SearchAsync<LogEntry>(request);
                return response.IsValidResponse ? response.Documents.ToList() : new List<LogEntry>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Kullanıcı log hatası: {ex.Message}");
                return new List<LogEntry>();
            }
        }
    }
}