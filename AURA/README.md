# A.U.R.A. — Multi-Agent Desktop OS

**A.U.R.A.** (Autonomous Unified Reasoning Assistant), C# ve .NET (WPF) üzerinde sıfırdan geliştirilmiş; yerel yapay zeka (Edge AI), canlı dış dünya veri kaynakları, sesli etkileşim ve SQL Server kalıcı hafızasını tek bir komuta merkezinde birleştiren **Multi-Agent (Çoklu Ajan) Masaüstü İşletim Sistemi** mimarisidir.

---

## Öne Çıkan Mimari Özellikler

* **5 Uzman Ajan & Merkezi Orkestrasyon (`Orchestrator`):**
  * **`PlannerAgent`:** SQL Server üzerinde görev, toplantı ve günlük yaşam rutini yönetimi + proaktif sesli hatırlatıcılar.
  * **`MailAgent`:** Gelen kutusu analizi, yer tutucusuz kurumsal e-posta üretimi ve Gmail oluşturma ekranı otomasyonu.
  * **`SocialMediaAgent`:** 1080x1080 sosyal medya görsel kartı üretimi, AI açıklama yazımı ve otonom günlük paylaşım akışı.
  * **`WebSearchAgent`:** Canlı hava durumu (Open-Meteo), anlık Döviz/Gram Altın kurları ve kategori bazlı (Siyasi, Spor, Sanat, Magazin) TR/EN gazete entegrasyonu.
  * **`SystemControlAgent`:** Gerçek zamanlı pil, RAM telemetrisi, ekran görüntüsü yakalama ve çalışma modu otomasyonu.
* **Akıllı Çoklu Ajan Zinciri (`Multi-Agent Chaining`):** Tek bir doğal dil cümlesindeki birden fazla görevi ayrıştırıp ilgili ajanları arka arkaya çalıştırır (`[Chain-ToolCall]`).
* **Kurumsal Güvenlik (`Human-in-the-Loop`):** E-posta gönderimi, sosyal medya paylaşımı ve sistem kapatma gibi kritik aksiyonlar öncesinde kullanıcıdan açık onay alır ve tüm kararları veritabanına loglar.
* **Hibrit & Gizlilik Odaklı Yapı:** Ses tanıma (`Whisper.net`) ve dil modeli (`Ollama / Gemma2:2b`) tamamen kullanıcının kendi donanımında offline çalışır.
* **Eller Serbest ("AURA" Wake-Word) & Çift Dil (`TR / EN`):** Ses seviyesi algılamalı (VAD) eller serbest uyandırma modu ve tek tıkla Türkçe/İngilizce arayüz + ses motoru geçişi.
* **Canlı Kokpit (Telemetry HUD) & Kalıcı Hafıza:** Code-First Entity Framework Core + SQL Server üzerinde `TaskItems` ve kara kutu `AgentLogs` takibi (ilk açılışta örnek ajanda otomatik oluşturulur).

---

## Teknoloji Yığını

* **Çekirdek & Arayüz:** C# 12, .NET 8, WPF (Custom HUD Telemetry UI)
* **Yerel Yapay Zeka (Edge AI):** Ollama (`gemma2:2b`), Whisper.net (`ggml-small`)
* **Ses İşleme:** NAudio (VAD destekli mikrofon yakalama ve akıcı TTS oynatma)
* **Veritabanı:** Microsoft SQL Server Express, Entity Framework Core (Code-First)

---

## Kurulum & Çalıştırma

1. **Gereksinimler:**
   * .NET 8 SDK
   * SQL Server Express (`.\SQLEXPRESS`)
   * Ollama kurulu olmalı ve terminalde şu model indirilmiş olmalıdır:
     ```bash
     ollama run gemma2:2b
     ```
2. **Projeyi Başlatma:**
   * Repoyu klonlayın ve `AURA.sln` dosyasını Visual Studio ile açıp **`F5`** tuşuna basın.
   * İlk açılışta çok dilli `ggml-small.bin` ses modeli otomatik indirilir ve SQL Server üzerinde `AuraDb` veritabanı örnek ajandayla birlikte oluşturulur.
