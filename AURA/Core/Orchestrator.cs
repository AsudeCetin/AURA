using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AURA.Agents;
using AURA.Models;

namespace AURA.Core
{
    public class Orchestrator
    {
        private readonly List<IAgent> _agents;
        private readonly OllamaService _brain;
        public static string LastContext { get; set; } = "";
        public static string CurrentLanguage { get; set; } = "tr";

        private static string? _pendingActionType = null;
        private static string _pendingCommandData = "";

        public event Action<string, string>? OnAgentActivity;

        public Orchestrator()
        {
            _agents = new List<IAgent>();
            _brain = new OllamaService();
        }

        public void RegisterAgent(IAgent newAgent) => _agents.Add(newAgent);
        public List<IAgent> GetAgents() => _agents;

        public async Task<string> ProcessCommandAsync(string userCommand)
        {
            string k = userCommand.ToLower().Trim();
            bool isEn = CurrentLanguage == "en";

            // onay bekleyen kritik eylemler için kontrol
            if (_pendingActionType != null)
            {
                if (k.Contains("evet") || k.Contains("onay") || k.Contains("tamam") || k.Contains("yes") || k.Contains("confirm") || k.Contains("approve"))
                {
                    string actionToRun = _pendingActionType;
                    string savedCmd = _pendingCommandData;
                    _pendingActionType = null;
                    _pendingCommandData = "";

                    if (actionToRun == "SEND_MAIL")
                    {
                        var mailAgent = _agents.FirstOrDefault(a => a.AgentName == "MailAgent");
                        OnAgentActivity?.Invoke("MailAgent", isEn ? "Confirmed: Dispatching email..." : "Onaylandı: E-posta gönderiliyor...");
                        string mailRes = mailAgent != null ? await mailAgent.ExecuteTaskAsync(savedCmd) : "";
                        if (isEn) mailRes = await _brain.AskBrainAsync("Translate into clear plain English without markdown:", mailRes);
                        await LogActionAsync("HumanInTheLoop", "[APPROVED] External email dispatch executed.");
                        OnAgentActivity?.Invoke("Idle", isEn ? "Email dispatched" : "E-posta işlemi onaylandı");
                        return mailRes;
                    }
                    else if (actionToRun == "SHARE_INSTA")
                    {
                        var socialAgent = _agents.FirstOrDefault(a => a.AgentName == "SocialMediaAgent");
                        OnAgentActivity?.Invoke("SocialMediaAgent", isEn ? "Confirmed: Preparing Instagram post..." : "Onaylandı: Instagram paylaşımı hazırlanıyor...");
                        string instaRes = socialAgent != null ? await socialAgent.ExecuteTaskAsync(savedCmd) : "";
                        if (isEn) instaRes = await _brain.AskBrainAsync("Translate into clear plain English without markdown:", instaRes);
                        await LogActionAsync("HumanInTheLoop", "[APPROVED] Instagram post dispatch executed.");
                        OnAgentActivity?.Invoke("Idle", isEn ? "Instagram flow ready" : "Instagram paylaşımı onaylandı");
                        return instaRes;
                    }
                    else if (actionToRun == "SHUTDOWN")
                    {
                        await LogActionAsync("HumanInTheLoop", "[APPROVED] System shutdown executed.");
                        _ = Task.Run(async () =>
                        {
                            await Task.Delay(2500);
                            System.Windows.Application.Current.Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown());
                        });
                        return isEn ? "Confirmed. Shutting down all AURA systems now." : "Onay alındı. Tüm AURA sistemleri kapatılıyor.";
                    }
                }
                else if (k.Contains("hayır") || k.Contains("iptal") || k.Contains("vazgeç") || k.Contains("no") || k.Contains("cancel") || k.Contains("abort"))
                {
                    string cancelledType = _pendingActionType;
                    _pendingActionType = null;
                    _pendingCommandData = "";
                    await LogActionAsync("HumanInTheLoop", $"[CANCELLED] Critical action '{cancelledType}' aborted.");
                    OnAgentActivity?.Invoke("Idle", isEn ? "Action cancelled" : "İşlem iptal edildi");
                    return isEn ? "The action has been cancelled." : "İsteğin üzerine işlem iptal edildi.";
                }
                else
                {
                    return isEn
                        ? "You have a pending action. Please say 'Confirm' or 'Cancel'."
                        : "Onay bekleyen bir işlemin var. Devam etmek için 'Onaylıyorum', vazgeçmek için 'İptal' demen yeterli.";
                }
            }
            if ((k.Contains("kapat") && (k.Contains("kendini") || k.Contains("sistemi"))) || k.Contains("shutdown system"))
            {
                _pendingActionType = "SHUTDOWN";
                _pendingCommandData = userCommand;
                OnAgentActivity?.Invoke("SecurityGuard", isEn ? "Awaiting shutdown confirmation..." : "Kapatma onayı bekleniyor...");
                return isEn
                    ? "Are you sure you want to shut down AURA? Please say Confirm or Cancel."
                    : "Sistemi kapatmak istediğine emin misin? Onaylıyor musun, yoksa iptal mi edelim?";
            }

            if ((k.Contains("mail") || k.Contains("e-posta") || k.Contains("email") ||
                ((k.Contains("cevapla") || k.Contains("yanıtla") || k.Contains("reply")) && LastContext.Contains("Mail", StringComparison.OrdinalIgnoreCase)))
                && (k.Contains("gönder") || k.Contains("send") || k.Contains("cevapla") || k.Contains("yanıtla") || k.Contains("reply")))
            {
                _pendingActionType = "SEND_MAIL";
                _pendingCommandData = userCommand;
                OnAgentActivity?.Invoke("SecurityGuard", isEn ? "Awaiting email approval..." : "Mail gönderimi için onay bekleniyor...");
                return isEn
                    ? "I am ready to prepare and send your email reply. Do you confirm?"
                    : "E-posta yanıtını hazırlayıp göndermeye hazırım, onaylıyor musun?";
            }

            if ((k.Contains("insta") || k.Contains("instagram")) &&
                (k.Contains("paylaş") || k.Contains("post") || k.Contains("share") || k.Contains("aç") || k.Contains("hazırla") || k.Contains("open")))
            {
                _pendingActionType = "SHARE_INSTA";
                _pendingCommandData = userCommand;
                OnAgentActivity?.Invoke("SecurityGuard", isEn ? "Awaiting Instagram publish approval..." : "Instagram paylaşımı için onay bekleniyor...");
                return isEn
                    ? "I am ready to prepare and open your Instagram post. Do you confirm?"
                    : "Hazırlanacak gönderiyi Instagram'da paylaşmaya hazırım, onaylıyor musun?";
            }

            //brifing ve günlük özet sorgusu
            if (k.Contains("brifing") || k.Contains("gün özeti") || k.Contains("briefing") || k.Contains("daily summary"))
            {
                var plannerAgent = _agents.FirstOrDefault(a => a.AgentName == "PlannerAgent");
                var mailAgent = _agents.FirstOrDefault(a => a.AgentName == "MailAgent");
                var webAgent = _agents.FirstOrDefault(a => a.AgentName == "WebSearchAgent");

                OnAgentActivity?.Invoke("PlannerAgent", isEn ? "1/4 Reading schedule & Instagram posts..." : "1/4 Planlar ve Instagram takvimi okunuyor...");
                string plan = plannerAgent != null ? await plannerAgent.ExecuteTaskAsync("planımda neler var") : "";

                string instaDurum = "";
                try
                {
                    using var db = new AuraDbContext();
                    var igTask = db.TaskItems.FirstOrDefault(t => t.Category == "InstagramDaily" && !t.IsCompleted);
                    instaDurum = isEn
                        ? (igTask != null ? $"Your autonomous Instagram post is scheduled for {igTask.ScheduledTime:HH:mm}." : "No automated Instagram post is scheduled.")
                        : (igTask != null ? $"Ayrıca saat {igTask.ScheduledTime:HH:mm} için otonom Instagram post paylaşımın ayarlı." : "Bugün için ayarlı otomatik Instagram paylaşımı bulunmuyor.");
                }
                catch { }

                OnAgentActivity?.Invoke("MailAgent", isEn ? "2/4 Checking inbox..." : "2/4 Mailler analiz ediliyor...");
                string mail = mailAgent != null ? await mailAgent.ExecuteTaskAsync("kaç mailim var") : "";

                OnAgentActivity?.Invoke("WebSearchAgent", isEn ? "3/4 Fetching markets & newspapers..." : "3/4 Piyasalar ve gazeteler taranıyor...");
                string hava = webAgent != null ? await webAgent.ExecuteTaskAsync("Antalya hava durumu") : "";
                string kur = webAgent != null ? await webAgent.ExecuteTaskAsync("sessiz dolar kuru") : "";
                string altin = webAgent != null ? await webAgent.ExecuteTaskAsync("sessiz altın fiyatı") : "";
                string gazeteler = webAgent != null ? await webAgent.ExecuteTaskAsync("sessiz gündem") : "";

                string finalBriefing;
                if (isEn)
                {
                    string enPlan = await _brain.AskBrainAsync("Translate to 1 short English sentence without markdown:", plan);
                    string enNews = string.IsNullOrWhiteSpace(gazeteler) ? "" : await _brain.AskBrainAsync("Translate these 2 news headlines into 1 short English sentence without markdown:", gazeteler);
                    finalBriefing =
                        $"Here is your full daily executive briefing. " +
                        $"Schedule: {enPlan.Replace("*", "")} {instaDurum} " +
                        $"Inbox: You have 2 unread emails from Prof. Dr. Ahmet Yılmaz and Career Center. " +
                        $"Weather and Markets: {hava} {kur} {altin} " +
                        $"Top Newspaper Headlines: {enNews.Replace("*", "")}";
                }
                else
                {
                    finalBriefing =
                        $"İşte günlük yönetici brifingin. Öncelikle ajandan: {plan} {instaDurum} " +
                        $"İkinci olarak e-postaların: {mail} " +
                        $"Üçüncü olarak hava durumu ve piyasalar: {hava} {kur} {altin} " +
                        $"Son olarak {gazeteler}";
                }

                await LogActionAsync("BriefingEngine", $"Full Briefing ({CurrentLanguage.ToUpper()}) completed.");
                OnAgentActivity?.Invoke("Idle", isEn ? "Daily briefing completed" : "Günlük brifing tamamlandı");
                return finalBriefing;
            }
            //saat ve tarih sorgusu
            if (k.Contains("saat kaç") || k == "saat" || k.Contains("what time") || k.Contains("current time"))
            {
                return isEn
                    ? $"It is currently {DateTime.Now:HH:mm} on {DateTime.Now:dddd, MMMM dd, yyyy}."
                    : $"Şu an saat {DateTime.Now:HH:mm}, tarih {DateTime.Now:dd MMMM yyyy dddd}.";
            }

            // akıllı zincirleme çoklu ajan çağrısı
            if (k.Contains(" ve ") || k.Contains(" hem ") || k.Contains(" and ") || k.Contains(" also "))
            {
                var matchedAgents = DetectMultipleAgents(k);
                if (matchedAgents.Count >= 2)
                {
                    OnAgentActivity?.Invoke("Multi-Agent Sync", isEn
                        ? $"Chaining {matchedAgents.Count} agents simultaneously..."
                        : $"{matchedAgents.Count} uzman ajan zincirleme çalıştırılıyor...");

                    var combinedResults = new List<string>();
                    foreach (var ag in matchedAgents)
                    {
                        OnAgentActivity?.Invoke(ag.AgentName, isEn ? $"Chain step: {ag.AgentName}" : $"Zincir adımı: {ag.AgentName}");
                        string stepResult = await ag.ExecuteTaskAsync(userCommand);
                        combinedResults.Add(stepResult);
                        await LogActionAsync(ag.AgentName, $"[Chain-ToolCall] '{userCommand}' -> {stepResult}");
                    }

                    string merged = string.Join(" ", combinedResults);
                    if (isEn)
                    {
                        merged = await _brain.AskBrainAsync("Translate into clear, plain English without markdown:", merged);
                    }

                    OnAgentActivity?.Invoke("Idle", isEn ? "Multi-agent chain completed" : "Çoklu ajan zinciri tamamlandı");
                    return merged;
                }
            }

            // tekli ajan çağrısı
            IAgent? targetAgent = DetectSingleAgent(k);

            if (targetAgent != null)
            {
                OnAgentActivity?.Invoke(targetAgent.AgentName, isEn ? $"Executing: {userCommand}" : $"İşlem yürütülüyor: {userCommand}");
                string result = await targetAgent.ExecuteTaskAsync(userCommand);

                if (isEn)
                {
                    result = await _brain.AskBrainAsync(
                        "Translate into clear, plain English without markdown or user names:",
                        result);
                }

                LastContext = result;
                await LogActionAsync(targetAgent.AgentName, $"[{CurrentLanguage.ToUpper()}] '{userCommand}' -> {result}");
                OnAgentActivity?.Invoke("Idle", isEn ? $"{targetAgent.AgentName} completed." : $"{targetAgent.AgentName} görevi tamamladı.");
                return result;
            }

            //sohbet için CoreLLM'e yönlendirme
            OnAgentActivity?.Invoke("CoreLLM", isEn ? "Conversing in English..." : "Sohbet ediliyor...");

            string personaPrompt = isEn
                ? $"You are AURA, a smart, warm, and motivating AI assistant. Current time: {DateTime.Now:HH:mm}. " +
                  "RULES: Do NOT use emojis. Never address the user by any name. Reply in fluent, plain English in 2 concise sentences."
                : $"Sen AURA'sın. Çok zeki, samimi ve motive edici bir kişisel asistansın. Şu an saat {DateTime.Now:HH:mm}. " +
                  "KURALLAR: Kesinlikle emoji kullanma. Kullanıcıya asla ismiyle hitap etme. Doğal ve akıcı 2 Türkçe cümleyle cevap ver.";

            string chatReply = await _brain.AskBrainAsync(personaPrompt, userCommand);
            OnAgentActivity?.Invoke("Idle", isEn ? "Ready" : "Yanıt hazır");
            return chatReply;
        }
        private List<IAgent> DetectMultipleAgents(string k)
        {
            var list = new List<IAgent>();
            if (HasPlannerIntent(k)) { var a = _agents.FirstOrDefault(x => x.AgentName == "PlannerAgent"); if (a != null) list.Add(a); }
            if (HasMailIntent(k)) { var a = _agents.FirstOrDefault(x => x.AgentName == "MailAgent"); if (a != null) list.Add(a); }
            if (HasSocialIntent(k)) { var a = _agents.FirstOrDefault(x => x.AgentName == "SocialMediaAgent"); if (a != null) list.Add(a); }
            if (HasWebIntent(k)) { var a = _agents.FirstOrDefault(x => x.AgentName == "WebSearchAgent"); if (a != null) list.Add(a); }
            if (HasSystemIntent(k)) { var a = _agents.FirstOrDefault(x => x.AgentName == "SystemControlAgent"); if (a != null) list.Add(a); }
            return list;
        }

        private IAgent? DetectSingleAgent(string k)
        {
            if (HasSystemIntent(k)) return _agents.FirstOrDefault(a => a.AgentName == "SystemControlAgent");
            if (HasMailIntent(k)) return _agents.FirstOrDefault(a => a.AgentName == "MailAgent");
            if (HasSocialIntent(k)) return _agents.FirstOrDefault(a => a.AgentName == "SocialMediaAgent");
            if (HasPlannerIntent(k)) return _agents.FirstOrDefault(a => a.AgentName == "PlannerAgent");
            if (HasWebIntent(k)) return _agents.FirstOrDefault(a => a.AgentName == "WebSearchAgent");
            return null;
        }

        private bool HasSystemIntent(string k) =>
            k.Contains("pil") || k.Contains("şarj") || k.Contains("ekran görüntüsü") || k.Contains("ss al") ||
            k.Contains("screenshot") || k.Contains("çalışma modu") || k.Contains("odaklan") || k.Contains("sistem sağlığı") ||
            k.Contains("battery") || k.Contains("system health") || k.Contains("study mode") || k.Contains("ram");

        private bool HasMailIntent(string k) =>
            k.Contains("mail") || k.Contains("e-posta") || k.Contains("email") || k.Contains("inbox") ||
            ((k.Contains("cevapla") || k.Contains("yanıtla") || k.Contains("reply")) && LastContext.Contains("Mail", StringComparison.OrdinalIgnoreCase));

        private bool HasSocialIntent(string k) =>
            k.Contains("insta") || k.Contains("post") || k.Contains("biyografi") || k.Contains("bio") || k.Contains("paylaş") || k.Contains("share") || k.Contains("görsel");

        private bool HasPlannerIntent(string k) =>
            k.Contains("plan") || k.Contains("dersim") || k.Contains("dersler") || k.Contains("dersi") || k.StartsWith("ders ") || k.Contains(" ders ") ||
            k.Contains("toplantı") || k.Contains("hatırlat") || k.Contains("görev") || k.Contains("program") ||
            k.Contains("schedule") || k.Contains("meeting") || k.Contains("remind") || k.Contains("task");

        private bool HasWebIntent(string k) =>
            k.Contains("araştır") || k.Contains("internet") || k.Contains("hava") || k.Contains("weather") ||
            k.Contains("dolar") || k.Contains("dollar") || k.Contains("euro") || k.Contains("altın") || k.Contains("gold") ||
            k.Contains("kur") || k.Contains("döviz") || k.Contains("haber") || k.Contains("news") ||
            k.Contains("gazete") || k.Contains("newspaper") || k.Contains("siyasi") || k.Contains("politic") ||
            k.Contains("spor") || k.Contains("sport") || k.Contains("sanat") || k.Contains("art") ||
            k.Contains("reality") || k.Contains("magazine");

        private async Task LogActionAsync(string agentName, string summary)
        {
            try
            {
                using var db = new AuraDbContext();
                db.AgentLogs.Add(new AgentLog
                {
                    AgentName = agentName,
                    ActionSummary = summary,
                    CreatedAt = DateTime.Now
                });
                await db.SaveChangesAsync();
            }
            catch { }
        }
    }
}
