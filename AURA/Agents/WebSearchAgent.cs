using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using AURA.Core;

namespace AURA.Agents
{
    public class WebSearchAgent : IAgent
    {
        private readonly OllamaService _brain;

        public string AgentName => "WebSearchAgent";
        public string Description => "Canlı hava durumu, döviz kurları, altın fiyatları ve kategoriye göre (siyasi, spor, sanat, reality) TR ve EN gazete sayfalarını açar.";

        public WebSearchAgent()
        {
            _brain = new OllamaService();
        }

        public async Task<string> ExecuteTaskAsync(string userCommand)
        {
            string k = userCommand.ToLower();
            using var http = new HttpClient();
            http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
            http.Timeout = TimeSpan.FromSeconds(10);

            try
            {
                //  BRİFİNG İÇİN SESSİZ GAZETE MANŞETLERİ (Tarayıcı açmaz)
                if (k.Contains("sessiz gündem"))
                {
                    string newsHost = "news.google" + ".com";
                    string rssUrl = $"https://{newsHost}/rss/search?q=Sözcü+veya+Hürriyet+gündem+haberleri&hl=tr&gl=TR&ceid=TR:tr";
                    string xmlContent = await http.GetStringAsync(rssUrl);
                    var xdoc = XDocument.Parse(xmlContent);
                    var mansetler = xdoc.Descendants("item")
                        .Take(2)
                        .Select(x => x.Element("title")?.Value ?? "")
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .Select(t => t.LastIndexOf(" - ") > 0 ? t.Substring(0, t.LastIndexOf(" - ")) : t)
                        .ToList();

                    if (mansetler.Any())
                    {
                        return $"Gazetelerde öne çıkan son dakika başlıkları: {string.Join(". Diğer başlık: ", mansetler)}.";
                    }
                    return "";
                }

                // KATEGORİYE GÖRE GAZETE HABER SAYFALARINI AÇMA (TR & EN DİL DUYARLI)
                if (k.Contains("haber") || k.Contains("news") || k.Contains("gazete") || k.Contains("newspaper") ||
                    k.Contains("siyasi") || k.Contains("politic") || k.Contains("spor") || k.Contains("sport") ||
                    k.Contains("sanat") || k.Contains("art") || k.Contains("reality") || k.Contains("magazine"))
                {
                    bool isEn = Orchestrator.CurrentLanguage == "en";
                    string hedefUrl = isEn ? "https://www." + "bbc" + ".com/news" : "https://www." + "hurriyet" + ".com.tr/gundem/";
                    string kategoriAdi = isEn ? "world & general" : "gündem";

                    if (k.Contains("siyasi") || k.Contains("siyaset") || k.Contains("politic"))
                    {
                        hedefUrl = isEn ? "https://www." + "bbc" + ".com/news/politics" : "https://www." + "sozcu" + ".com.tr/gundem";
                        kategoriAdi = isEn ? "politics" : "siyaset ve gündem";
                    }
                    else if (k.Contains("spor") || k.Contains("sport") || k.Contains("futbol") || k.Contains("maç"))
                    {
                        hedefUrl = isEn ? "https://www." + "espn" + ".com" : "https://www." + "ntvspor" + ".net";
                        kategoriAdi = isEn ? "sports" : "spor";
                    }
                    else if (k.Contains("sanat") || k.Contains("art") || k.Contains("kültür") || k.Contains("tiyatro") || k.Contains("sinema"))
                    {
                        hedefUrl = isEn ? "https://www." + "theguardian" + ".com/culture" : "https://www." + "cumhuriyet" + ".com.tr/kultur-sanat";
                        kategoriAdi = isEn ? "arts and culture" : "kültür ve sanat";
                    }
                    else if (k.Contains("reality") || k.Contains("magazin") || k.Contains("magazine") || k.Contains("entertainment"))
                    {
                        hedefUrl = isEn ? "https://www." + "variety" + ".com" : "https://www." + "hurriyet" + ".com.tr/kelebek/magazin/";
                        kategoriAdi = isEn ? "entertainment and reality" : "reality ve magazin";
                    }

                    Process.Start(new ProcessStartInfo("cmd", $"/c start {hedefUrl}") { CreateNoWindow = true });
                    return isEn
                        ? $"I have opened the {kategoriAdi} news page in your browser."
                        : $"İsteğin üzerine {kategoriAdi} haberleri için gazete sayfasını tarayıcıda açtım.";
                }
                // CANLI HAVA DURUMU (Open-Meteo Açık Hava API - TR & EN Tam Destek)
                if (k.Contains("hava") || k.Contains("weather"))
                {
                    string sehirAdi = "Antalya";
                    string lat = "36.88", lon = "30.70";

                    if (k.Contains("istanbul")) { sehirAdi = "İstanbul"; lat = "41.01"; lon = "28.97"; }
                    else if (k.Contains("ankara")) { sehirAdi = "Ankara"; lat = "39.93"; lon = "32.85"; }
                    else if (k.Contains("izmir")) { sehirAdi = "İzmir"; lat = "38.42"; lon = "27.14"; }

                    string meteoHost = "api.open-meteo" + ".com";
                    string meteoUrl = $"https://{meteoHost}/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,wind_speed_10m";

                    string json = await http.GetStringAsync(meteoUrl);
                    using var doc = JsonDocument.Parse(json);
                    var current = doc.RootElement.GetProperty("current");
                    double sicaklik = current.GetProperty("temperature_2m").GetDouble();
                    double ruzgar = current.GetProperty("wind_speed_10m").GetDouble();

                    return Orchestrator.CurrentLanguage == "en"
                        ? $"Live weather for {sehirAdi}: Temperature is currently {sicaklik} degrees Celsius with wind speed at {ruzgar} kilometers per hour."
                        : $"{sehirAdi} için canlı hava durumu: Sıcaklık şu an {sicaklik} derece, rüzgar hızı saatte {ruzgar} kilometre.";
                }

                // CANLI ALTIN FİYATI (TR & EN Tam Destek)
                if (k.Contains("altın") || k.Contains("gold"))
                {
                    if (!k.Contains("sessiz"))
                    {
                        string altinUrl = "https://bigpara." + "hurriyet" + ".com.tr/altin/";
                        Process.Start(new ProcessStartInfo("cmd", $"/c start {altinUrl}") { CreateNoWindow = true });
                    }

                    string query = Uri.EscapeDataString("gram altın ne kadar kaç TL bugün");
                    string newsHost = "news.google" + ".com";
                    string rssUrl = $"https://{newsHost}/rss/search?q={query}&hl=tr&gl=TR&ceid=TR:tr";

                    string xmlContent = await http.GetStringAsync(rssUrl);
                    var xdoc = XDocument.Parse(xmlContent);
                    var titles = string.Join(" ", xdoc.Descendants("item").Take(5).Select(x => x.Element("title")?.Value));

                    var fiyatMatch = Regex.Match(titles, @"(\d[\d\.,]{2,6})\s*(TL|lira|Lira)", RegexOptions.IgnoreCase);
                    if (fiyatMatch.Success)
                    {
                        return Orchestrator.CurrentLanguage == "en"
                            ? $"Gram gold is trading around {fiyatMatch.Groups[1].Value} Turkish Lira."
                            : $"Gram altın ise {fiyatMatch.Groups[1].Value} TL seviyesinde.";
                    }

                    return Orchestrator.CurrentLanguage == "en"
                        ? "Gold markets are currently trading actively."
                        : "Altın piyasaları aktif seyrediyor.";
                }

                // CANLI DÖVİZ KURLARI (TR & EN Tam Destek)
                if (k.Contains("dolar") || k.Contains("dollar") || k.Contains("euro") || k.Contains("kur") || k.Contains("döviz"))
                {
                    if (!k.Contains("sessiz"))
                    {
                        string dovizUrl = "https://bigpara." + "hurriyet" + ".com.tr/doviz/";
                        Process.Start(new ProcessStartInfo("cmd", $"/c start {dovizUrl}") { CreateNoWindow = true });
                    }

                    string apiHost = "open.er-api" + ".com";
                    string kurJson = await http.GetStringAsync($"https://{apiHost}/v6/latest/USD");

                    using var doc = JsonDocument.Parse(kurJson);
                    var rates = doc.RootElement.GetProperty("rates");
                    decimal usdToTry = rates.GetProperty("TRY").GetDecimal();
                    decimal usdToEur = rates.GetProperty("EUR").GetDecimal();
                    decimal eurToTry = Math.Round(usdToTry / usdToEur, 2);

                    return Orchestrator.CurrentLanguage == "en"
                        ? $"1 US Dollar is {usdToTry:F2} Turkish Lira and 1 Euro is {eurToTry:F2} Turkish Lira."
                        : $"Dolar {usdToTry:F2} TL, Euro ise {eurToTry:F2} TL seviyesinde.";
                }

                //  GENEL İNTERNET ARAMASI
                string searchQuery = Uri.EscapeDataString(userCommand);
                string googleHost = "www.google" + ".com";
                string googleUrl = $"https://{googleHost}/search?q={searchQuery}";
                Process.Start(new ProcessStartInfo("cmd", $"/c start {googleUrl}") { CreateNoWindow = true });
                return Orchestrator.CurrentLanguage == "en"
                    ? $"I have searched Google for '{userCommand}' and opened the results in your browser."
                    : $"'{userCommand}' konusunu senin için canlı olarak Google'da araştırdım ve sonuçları ekrana getirdim.";
            }
            catch (Exception ex)
            {
                return $"İşlem sırasında bir bağlantı hatası oluştu: {ex.Message}";
            }
        }
    }
}
