using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AURA.Core
{
    public class OllamaService
    {
        private readonly HttpClient _httpClient;
        private readonly string _modelName;

        public OllamaService(string modelName = "gemma2:2b")
        {
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromMinutes(2);
            _modelName = modelName;
        }

        public async Task<string> AskBrainAsync(string systemInstruction, string userMessage)
        {
            string url = "http://localhost:11434/api/generate";
            string fullPrompt = $"{systemInstruction}\n\nKullanıcı: {userMessage}\nAsistan (Kesinlikle emoji kullanma, sadece dil bilgisine uygun ve akıcı Türkçe cevap ver):";

            var requestData = new
            {
                model = _modelName,
                prompt = fullPrompt,
                stream = false,
                options = new
                {
                    num_predict = 150,
                    temperature = 0.45
                }
            };

            string jsonContent = JsonSerializer.Serialize(requestData);
            var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            try
            {
                HttpResponseMessage response = await _httpClient.PostAsync(url, content);
                response.EnsureSuccessStatusCode();

                string responseJson = await response.Content.ReadAsStringAsync();

                using JsonDocument doc = JsonDocument.Parse(responseJson);
                if (doc.RootElement.TryGetProperty("response", out JsonElement responseElement))
                {
                    return responseElement.GetString()?.Trim() ?? "Boş yanıt döndü.";
                }

                return "Yanıt çözümlenemedi.";
            }
            catch (Exception ex)
            {
                return $"Yerel beyne ulaşılamadı. Hata: {ex.Message}";
            }
        }
    }
}
