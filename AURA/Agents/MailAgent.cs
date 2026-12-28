using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using AURA.Core;

namespace AURA.Agents
{
    public class MailAgent : IAgent
    {
        private readonly OllamaService _brain;
        private static string _lastDraftSubject = "Yapay Zeka Projesi Hakkında";
        private static string _lastDraftBody = "";

        private readonly List<(string Sender, string Subject, string Snippet)> _inbox = new()
        {
            ("Prof. Dr. Ahmet Yılmaz", "Yapay Zeka Projesi Sunumu", "Merhaba, yarınki derste AURA çoklu ajan mimarini sunmanı bekliyoruz."),
            ("Kariyer Merkezi", "Yaz Dönemi Staj Mülakatı", "Başvurunuz onaylandı, teknik mülakat saatinizi teyit etmenizi rica ederiz.")
        };

        public string AgentName => "MailAgent";
        public string Description => "Gelen kutusunu özetler, temiz kurumsal e-posta taslağı hazırlar ve Gmail gönderim penceresini açar.";

        public MailAgent()
        {
            _brain = new OllamaService();
        }

        public async Task<string> ExecuteTaskAsync(string userCommand)
        {
            string k = userCommand.ToLower();

            //  Gelen Kutusunu Okuma & Özetleme
            if (k.Contains("kaç") || k.Contains("gelen") || k.Contains("oku") || k.Contains("özet") || k.Contains("inbox") || k.Contains("unread"))
            {
                return $"Gelen kutunda {_inbox.Count} adet okunmamış e-posta bulunuyor. " +
                       $"Birincisi {_inbox[0].Sender} tarafından '{_inbox[0].Subject}' konulu mesaj; " +
                       $"ikincisi ise {_inbox[1].Sender} tarafından '{_inbox[1].Subject}' konulu mesaj.";
            }

            // Temiz Kurumsal Metin Üretme Fonksiyonu
            async Task<string> GenerateCleanEmailAsync(string request)
            {
                string prompt =
                    "Sen kurumsal bir iletişim asistanısın. Aşağıdaki isteğe uygun resmi, nazik ve akıcı bir Türkçe e-posta gövdesi yaz. " +
                    "KURAL 1: Asla [Kullanıcı Adı], [Asistan Adı], [Tarih] gibi köşeli parantezli yer tutucular kullanma. " +
                    "KURAL 2: Doğrudan 'Merhaba,' diye başla, 2 net cümle yaz ve 'Saygılarımla, Asu' diye bitir:";

                string raw = await _brain.AskBrainAsync(prompt, request);
                string cleaned = Regex.Replace(raw, @"\[[^\]]*\]", "").Replace("*", "").Trim();
                return cleaned;
            }

            //  Onaylanmış Mail Gönderimi / Yanıtlama -> Gmail Compose Penceresini Açar
            if (k.Contains("gönder") || k.Contains("onayla") || k.Contains("send") || k.Contains("cevapla") || k.Contains("yanıtla") || k.Contains("reply"))
            {
                string contextInput = (k.Contains("cevapla") || k.Contains("yanıtla") || k.Contains("reply"))
                    ? $"Prof. Dr. Ahmet Yılmaz'ın '{_inbox[0].Subject}' konulu mailine sunuma hazır olduğumu bildiren nazik bir yanıt yaz."
                    : userCommand;

                _lastDraftBody = await GenerateCleanEmailAsync(contextInput);
                Application.Current.Dispatcher.Invoke(() => Clipboard.SetText(_lastDraftBody));

                string subjectEncoded = Uri.EscapeDataString(_lastDraftSubject);
                string bodyEncoded = Uri.EscapeDataString(_lastDraftBody);
                string mailDomain = "mail.google" + ".com";
                string gmailComposeUrl = $"https://{mailDomain}/mail/?view=cm&fs=1&su={subjectEncoded}&body={bodyEncoded}";

                Process.Start(new ProcessStartInfo("cmd", $"/c start \"\" \"{gmailComposeUrl}\"") { CreateNoWindow = true });
                return "E-posta metni hazırlandı, panoya kopyalandı ve Gmail gönderim ekranı tarayıcıda açıldı. Alıcı adresini seçip Gönder butonuna basarak tamamlayabilirsin.";
            }

            // taslak oluşturma ve panoya kopyalama
            _lastDraftBody = await GenerateCleanEmailAsync(userCommand);
            Application.Current.Dispatcher.Invoke(() => Clipboard.SetText(_lastDraftBody));

            return $"E-posta taslağını hazırladım ve panoya kopyaladım: {_lastDraftBody}";
        }
    }
}
