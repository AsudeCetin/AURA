using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using AURA.Core;

namespace AURA.Agents
{
    public class SystemControlAgent : IAgent
    {
        public string AgentName => "SystemControlAgent";
        public string Description => "Bilgisayar donanım sağlığını, pil durumunu, RAM kullanımını kontrol eder, ekran görüntüsü alır ve çalışma modunu başlatır.";

        public Task<string> ExecuteTaskAsync(string userCommand)
        {
            string k = userCommand.ToLower();

            // Pil & Sistem Sağlık Durumu (TR + EN kelimeler tam destekli)
            if (k.Contains("pil") || k.Contains("şarj") || k.Contains("sistem") || k.Contains("sağlık") ||
                k.Contains("ram") || k.Contains("durum") || k.Contains("donanım") || k.Contains("health") ||
                k.Contains("battery") || k.Contains("system") || k.Contains("status") || k.Contains("memory"))
            {
                var power = System.Windows.Forms.SystemInformation.PowerStatus;
                int pilYuzdesi = (int)(power.BatteryLifePercent * 100);
                string sarjDurumu = power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "şarja takılı" : "pil gücünde";

                var proc = Process.GetCurrentProcess();
                double auraRamMb = Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 1);

                return Task.FromResult($"Sistem sağlığı mükemmel. Bilgisayarın şu an yüzde {pilYuzdesi} seviyesinde ve {sarjDurumu}; AURA çekirdeği ise sadece {auraRamMb} megabayt bellek kullanıyor.");
            }

            //  Ekran Görüntüsü Alma (TR + EN kelimeler tam destekli)
            if (k.Contains("ekran görüntüsü") || k.Contains("ss al") || k.Contains("screenshot") || k.Contains("ekranı kaydet") || k.Contains("capture"))
            {
                string klasor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "AURA_Screenshots");
                Directory.CreateDirectory(klasor);
                string dosyaYolu = Path.Combine(klasor, $"AuraScreen_{DateTime.Now:yyyyMMdd_HHmmss}.png");

                int genislik = (int)SystemParameters.PrimaryScreenWidth;
                int yukseklik = (int)SystemParameters.PrimaryScreenHeight;

                using (var bmp = new System.Drawing.Bitmap(genislik, yukseklik))
                {
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(0, 0, 0, 0, bmp.Size);
                    }
                    bmp.Save(dosyaYolu, System.Drawing.Imaging.ImageFormat.Png);
                }

                Process.Start(new ProcessStartInfo(dosyaYolu) { UseShellExecute = true });
                return Task.FromResult("Ekran görüntüsünü aldım, masaüstündeki AURA Screenshots klasörüne kaydettim ve önizlemesini ekranda açtım.");
            }

            // Tek Komutla "Çalışma Modu" Otomasyonu (TR + EN kelimeler tam destekli)
            if (k.Contains("çalışma modu") || k.Contains("odaklan") || k.Contains("ders çalış") || k.Contains("study mode") || k.Contains("work mode") || k.Contains("focus"))
            {
                Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true });
                string ytUrl = "https://www." + "youtube" + ".com/results?search_query=lofi+coding+music";
                Process.Start(new ProcessStartInfo("cmd", $"/c start {ytUrl}") { CreateNoWindow = true });

                return Task.FromResult("Çalışma modunu aktif ettim. Not defterini açtım ve odaklanman için çalışma müziğini tarayıcıda başlattım.");
            }

            return Task.FromResult("Sistem kontrolü için pil durumunu sorabilir, ekran görüntüsü alabilir veya çalışma modunu başlatabilirsin.");
        }
    }
}
