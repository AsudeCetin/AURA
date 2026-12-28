using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using NAudio.Wave;
using Whisper.net;
using Whisper.net.Ggml;
using AURA.Agents;
using AURA.Core;

namespace AURA
{
    public partial class MainWindow : Window
    {
        private WhisperFactory? _whisperFactory;
        private WhisperProcessor? _processor;
        private WaveOutEvent? _waveOut;
        private AudioFileReader? _audioReader;
        private int _speakVersion = 0;
        private readonly string _modelPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ggml-small.bin");
        private bool _isListening = false;
        private bool _handsFreeMode = false;

        private readonly Orchestrator _orchestrator;
        private readonly DispatcherTimer _reminderTimer = new DispatcherTimer();
        private readonly DispatcherTimer _telemetryTimer = new DispatcherTimer();

        private TextBlock TxtStatus = new();
        private TextBlock TxtUser = new();
        private TextBlock TxtAura = new();
        private Button BtnListen = new();
        private TextBox TxtCommandInput = new();
        private Button BtnSend = new();
        private Button BtnLangToggle = new();
        private Button BtnHandsFree = new();
        private Button BtnBrief = new();
        private Button BtnHealth = new();

        private TextBlock TxtClock = new();
        private TextBlock TxtHardware = new();
        private TextBlock TxtActiveAgent = new();
        private StackPanel PanelAgentsList = new();
        private StackPanel PanelDbTasks = new();
        private StackPanel PanelDbLogs = new();
        private readonly Dictionary<string, (Ellipse Dot, TextBlock Badge)> _agentIndicators = new();

        public MainWindow()
        {
            InitializeComponent();
            this.Title = "A.U.R.A. Multi-Agent OS — Command Center";
            this.Width = 1180;
            this.Height = 720;
            this.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            this.ResizeMode = ResizeMode.CanMinimize;

            _orchestrator = new Orchestrator();
            _orchestrator.RegisterAgent(new PlannerAgent());
            _orchestrator.RegisterAgent(new MailAgent());
            _orchestrator.RegisterAgent(new SocialMediaAgent());
            _orchestrator.RegisterAgent(new WebSearchAgent());
            _orchestrator.RegisterAgent(new SystemControlAgent());

            _orchestrator.OnAgentActivity += (agentName, statusMsg) =>
            {
                Dispatcher.Invoke(() =>
                {
                    TxtActiveAgent.Text = statusMsg;
                    UpdateAgentLights(agentName);
                    if (agentName == "Idle") RefreshDatabaseTelemetry();
                });
            };

            BuildUI();
            StartProactiveReminderTimer();
            StartTelemetryTimer();
            Loaded += MainWindow_Loaded;
        }

        private async void SwitchLanguage(string targetLang)
        {
            Orchestrator.CurrentLanguage = targetLang;
            bool isEn = targetLang == "en";

            if (_whisperFactory != null)
            {
                var oldProcessor = _processor;
                _processor = null;

                if (oldProcessor != null)
                {
                    try { await oldProcessor.DisposeAsync(); } catch { }
                }

                _processor = _whisperFactory.CreateBuilder().WithLanguage(isEn ? "en" : "tr").Build();
            }

            BtnLangToggle.Content = isEn ? "LANG: EN" : "DİL: TR";
            BtnHandsFree.Content = isEn
                ? (_handsFreeMode ? "HANDS-FREE: ON" : "HANDS-FREE: OFF")
                : (_handsFreeMode ? "OTO-DİNLE: AÇIK" : "OTO-DİNLE: KAPALI");
            BtnListen.Content = isEn ? "LISTEN" : "DİNLE";
            BtnSend.Content = isEn ? "SEND" : "GÖNDER";
            BtnBrief.Content = isEn ? "DAILY BRIEFING" : "GÜNLÜK BRİFİNG";
            BtnHealth.Content = isEn ? "SYSTEM HEALTH" : "SİSTEM SAĞLIĞI";
            TxtStatus.Text = isEn ? "ONLINE — 5 EXPERT AGENTS & COCKPIT ACTIVE" : "ÇEVRİMİÇİ — 5 UZMAN AJAN & KOKPİT AKTİF";

            Speak(isEn
                ? "Language switched to English. How can I assist you today?"
                : "Dil Türkçe olarak ayarlandı. Senin için nasıl yardımcı olabilirim?");
        }

        private void ToggleHandsFreeMode()
        {
            _handsFreeMode = !_handsFreeMode;
            bool isEn = Orchestrator.CurrentLanguage == "en";

            BtnHandsFree.Content = isEn
                ? (_handsFreeMode ? "HANDS-FREE: ON" : "HANDS-FREE: OFF")
                : (_handsFreeMode ? "OTO-DİNLE: AÇIK" : "OTO-DİNLE: KAPALI");

            BtnHandsFree.BorderBrush = _handsFreeMode
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22C55E"))
                : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3F3F46"));

            if (_handsFreeMode)
            {
                Speak(isEn
                    ? "Hands-free wake word mode activated. Say AURA followed by your command."
                    : "Eller serbest modu açıldı. Komutunun başına AURA demen yeterli.");
                _ = StartHandsFreeLoopAsync();
            }
            else
            {
                Speak(isEn ? "Hands-free mode turned off." : "Eller serbest modu kapatıldı.");
            }
        }
        private void StartTelemetryTimer()
        {
            _telemetryTimer.Interval = TimeSpan.FromSeconds(2);
            _telemetryTimer.Tick += (s, e) =>
            {
                TxtClock.Text = DateTime.Now.ToString("HH:mm:ss  |  dd MMMM yyyy");
                try
                {
                    var power = System.Windows.Forms.SystemInformation.PowerStatus;
                    int pil = (int)(power.BatteryLifePercent * 100);
                    double ramMb = Math.Round(Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0), 0);
                    TxtHardware.Text = $"BATARYA: %{pil}   •   AURA BELLEK: {ramMb} MB   •   LLM: GEMMA2:2B";
                }
                catch { }
            };
            _telemetryTimer.Start();
            RefreshDatabaseTelemetry();
        }

        private void RefreshDatabaseTelemetry()
        {
            try
            {
                using var db = new AuraDbContext();

                PanelDbTasks.Children.Clear();
                var tasks = db.TaskItems
                    .Where(t => !t.IsCompleted)
                    .OrderBy(t => t.ScheduledTime)
                    .Take(4)
                    .ToList();

                if (!tasks.Any())
                {
                    PanelDbTasks.Children.Add(new TextBlock
                    {
                        Text = "• Kayıtlı aktif görev bulunmuyor.",
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#71717A")),
                        FontSize = 11.5,
                        Margin = new Thickness(0, 2, 0, 2)
                    });
                }
                else
                {
                    foreach (var t in tasks)
                    {
                        PanelDbTasks.Children.Add(new TextBlock
                        {
                            Text = $"• [{t.ScheduledTime:HH:mm}] {t.Title}",
                            Foreground = Brushes.White,
                            FontSize = 12,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            Margin = new Thickness(0, 3, 0, 3)
                        });
                    }
                }

                PanelDbLogs.Children.Clear();
                var logs = db.AgentLogs
                    .OrderByDescending(l => l.CreatedAt)
                    .Take(4)
                    .ToList();

                foreach (var log in logs)
                {
                    PanelDbLogs.Children.Add(new TextBlock
                    {
                        Text = $"[{log.CreatedAt:HH:mm}] {log.AgentName}: {log.ActionSummary}",
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A1A1AA")),
                        FontSize = 11,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 2, 0, 2)
                    });
                }
            }
            catch { }
        }

        private void UpdateAgentLights(string activeAgentName)
        {
            bool isEn = Orchestrator.CurrentLanguage == "en";
            foreach (var kvp in _agentIndicators)
            {
                bool isActive = activeAgentName.Equals(kvp.Key, StringComparison.OrdinalIgnoreCase) || activeAgentName == "Multi-Agent Sync";
                kvp.Value.Dot.Fill = isActive
                    ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22C55E"))
                    : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3F3F46"));
                kvp.Value.Badge.Text = isActive ? (isEn ? "ACTIVE" : "AKTİF") : (isEn ? "READY" : "HAZIR");
                kvp.Value.Badge.Foreground = isActive
                    ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4ADE80"))
                    : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#71717A"));
            }
        }

        private void StartProactiveReminderTimer()
        {
            _reminderTimer.Interval = TimeSpan.FromSeconds(15);
            _reminderTimer.Tick += async (s, e) =>
            {
                try
                {
                    using var db = new AuraDbContext();
                    var dueTasks = db.TaskItems
                        .Where(t => !t.IsNotified && !t.IsCompleted && t.ScheduledTime <= DateTime.Now)
                        .ToList();

                    foreach (var task in dueTasks)
                    {
                        if (task.Category == "InstagramDaily")
                        {
                            task.ScheduledTime = task.ScheduledTime.AddDays(1);
                            await db.SaveChangesAsync();

                            TxtStatus.Text = "OTONOM INSTAGRAM PAYLAŞIMI ÇALIŞIYOR...";
                            var socialAgent = new SocialMediaAgent();
                            string sonuc = await socialAgent.PrepareAndOpenInstagramAsync(task.Title);
                            Speak($"Paylaşım vakti geldi. {sonuc}");
                        }
                        else
                        {
                            task.IsNotified = true;
                            await db.SaveChangesAsync();

                            TxtStatus.Text = "PROAKTİF HATIRLATICI AKTİF";
                            Speak($"Yaklaşan planını hatırlatıyorum: {task.Title}.");
                        }
                        RefreshDatabaseTelemetry();
                    }
                }
                catch { }
            };
            _reminderTimer.Start();
        }
        private void BuildUI()
        {
            var rootGrid = new Grid();
            var beyazVurgu = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
            var arkaPlanKoyu = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#09090B"));
            var yariSaydamKart = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CC111115"));
            var kokpitKart = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E60D0D11"));
            var griSinir = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#27272A"));
            var solukMetin = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A1A1AA"));

            this.Background = arkaPlanKoyu;

            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            var leftGrid = new Grid();
            Grid.SetColumn(leftGrid, 0);

            try
            {
                var bgImage = new Image
                {
                    Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/aura_bg.png")),
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Opacity = 0.65
                };
                leftGrid.Children.Add(bgImage);
            }
            catch { }

            BtnHandsFree = CreateQuickButton("OTO-DİNLE: KAPALI");
            BtnHandsFree.HorizontalAlignment = HorizontalAlignment.Left;
            BtnHandsFree.VerticalAlignment = VerticalAlignment.Top;
            BtnHandsFree.Margin = new Thickness(22, 22, 0, 0);
            BtnHandsFree.Click += (s, e) => ToggleHandsFreeMode();
            leftGrid.Children.Add(BtnHandsFree);

            BtnLangToggle = CreateQuickButton("DİL: TR");
            BtnLangToggle.HorizontalAlignment = HorizontalAlignment.Right;
            BtnLangToggle.VerticalAlignment = VerticalAlignment.Top;
            BtnLangToggle.Margin = new Thickness(0, 22, 22, 0);
            BtnLangToggle.Click += (s, e) =>
            {
                string nextLang = Orchestrator.CurrentLanguage == "tr" ? "en" : "tr";
                SwitchLanguage(nextLang);
            };
            leftGrid.Children.Add(BtnLangToggle);

            var topPanel = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 22, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            topPanel.Children.Add(new TextBlock
            {
                Text = "A U R A",
                Foreground = beyazVurgu,
                FontSize = 30,
                FontWeight = FontWeights.Light,
                FontFamily = new FontFamily("Segoe UI"),
                HorizontalAlignment = HorizontalAlignment.Center
            });

            TxtStatus = new TextBlock
            {
                Text = "Sistem hazırlanıyor...",
                Foreground = solukMetin,
                FontSize = 11.5,
                FontFamily = new FontFamily("Segoe UI"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };

            topPanel.Children.Add(TxtStatus);
            leftGrid.Children.Add(topPanel);

            var bottomContainer = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(28, 0, 20, 22)
            };

            var actionRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 14)
            };

            BtnBrief = CreateQuickButton("GÜNLÜK BRİFİNG");
            BtnBrief.Click += async (s, e) =>
            {
                string cmd = Orchestrator.CurrentLanguage == "en" ? "Daily briefing" : "Günlük brifing ver";
                TxtUser.Text = $"Sen: {cmd}";
                await HandleCommandAsync(cmd);
            };

            var roundTemplate = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, beyazVurgu);
            borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(2));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(40));
            var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentPresenter);
            roundTemplate.VisualTree = borderFactory;

            BtnListen = new Button
            {
                Content = "DİNLE",
                Width = 80,
                Height = 80,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI"),
                Foreground = arkaPlanKoyu,
                Background = beyazVurgu,
                Template = roundTemplate,
                Margin = new Thickness(18, 0, 18, 0),
                Cursor = Cursors.Hand,
                Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 20, ShadowDepth = 0, Opacity = 0.25 }
            };
            BtnListen.Click += BtnListen_Click;

            BtnHealth = CreateQuickButton("SİSTEM SAĞLIĞI");
            BtnHealth.Click += async (s, e) =>
            {
                string cmd = Orchestrator.CurrentLanguage == "en" ? "System health" : "Sistem sağlığı nasıl?";
                TxtUser.Text = $"Sen: {cmd}";
                await HandleCommandAsync(cmd);
            };

            actionRow.Children.Add(BtnBrief);
            actionRow.Children.Add(BtnListen);
            actionRow.Children.Add(BtnHealth);
            bottomContainer.Children.Add(actionRow);

            var bottomBox = new Border
            {
                Background = yariSaydamKart,
                BorderBrush = griSinir,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16)
            };

            var bottomStack = new StackPanel();

            TxtUser = new TextBlock
            {
                Text = "Sen: ...",
                Foreground = solukMetin,
                FontSize = 13,
                FontFamily = new FontFamily("Segoe UI"),
                TextWrapping = TextWrapping.Wrap
            };

            TxtAura = new TextBlock
            {
                Text = "AURA: Sistem başlatılıyor, lütfen bekleyin...",
                Foreground = beyazVurgu,
                FontSize = 14,
                FontFamily = new FontFamily("Segoe UI"),
                TextWrapping = TextWrapping.Wrap
            };

            var auraScroll = new ScrollViewer
            {
                MaxHeight = 135,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 6, 0, 12),
                Content = TxtAura
            };

            var inputGrid = new Grid();
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TxtCommandInput = new TextBox
            {
                Height = 35,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#18181F")),
                Foreground = beyazVurgu,
                CaretBrush = beyazVurgu,
                BorderBrush = griSinir,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 10, 0),
                FontSize = 13,
                FontFamily = new FontFamily("Segoe UI")
            };
            TxtCommandInput.KeyDown += TxtCommandInput_KeyDown;

            BtnSend = new Button
            {
                Content = "GÖNDER",
                Width = 85,
                Height = 35,
                Margin = new Thickness(8, 0, 0, 0),
                Background = beyazVurgu,
                Foreground = arkaPlanKoyu,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                FontFamily = new FontFamily("Segoe UI"),
                Cursor = Cursors.Hand
            };
            BtnSend.Click += BtnSend_Click;

            Grid.SetColumn(TxtCommandInput, 0);
            Grid.SetColumn(BtnSend, 1);
            inputGrid.Children.Add(TxtCommandInput);
            inputGrid.Children.Add(BtnSend);

            bottomStack.Children.Add(TxtUser);
            bottomStack.Children.Add(auraScroll);
            bottomStack.Children.Add(inputGrid);
            bottomBox.Child = bottomStack;
            bottomContainer.Children.Add(bottomBox);
            leftGrid.Children.Add(bottomContainer);
            var rightBorder = new Border
            {
                Background = kokpitKart,
                BorderBrush = griSinir,
                BorderThickness = new Thickness(1, 0, 0, 0),
                Padding = new Thickness(20)
            };
            Grid.SetColumn(rightBorder, 1);

            var rightStack = new StackPanel();

            TxtClock = new TextBlock
            {
                Text = DateTime.Now.ToString("HH:mm:ss  |  dd MMMM yyyy"),
                Foreground = beyazVurgu,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Consolas")
            };

            TxtHardware = new TextBlock
            {
                Text = "BATARYA: --   •   BELLEK: -- MB   •   LLM: GEMMA2:2B",
                Foreground = solukMetin,
                FontSize = 10.5,
                FontFamily = new FontFamily("Consolas"),
                Margin = new Thickness(0, 4, 0, 14)
            };

            rightStack.Children.Add(TxtClock);
            rightStack.Children.Add(TxtHardware);

            var activeBox = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16161C")),
                BorderBrush = griSinir,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 14)
            };
            TxtActiveAgent = new TextBlock
            {
                Text = "Çekirdek beklemede — Komut bekleniyor",
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4ADE80")),
                FontSize = 11.5,
                FontFamily = new FontFamily("Consolas"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            activeBox.Child = TxtActiveAgent;
            rightStack.Children.Add(activeBox);

            rightStack.Children.Add(CreateSectionHeader("MULTI-AGENT ÇEKİRDEK DURUMU (5 UZMAN)"));
            PanelAgentsList = new StackPanel { Margin = new Thickness(0, 4, 0, 14) };
            var agents = new List<string> { "PlannerAgent", "MailAgent", "SocialMediaAgent", "WebSearchAgent", "SystemControlAgent" };
            foreach (var ag in agents)
            {
                var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var dot = new Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3F3F46")),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var nameTxt = new TextBlock
                {
                    Text = ag,
                    Foreground = beyazVurgu,
                    FontSize = 12,
                    FontFamily = new FontFamily("Consolas")
                };
                var badgeTxt = new TextBlock
                {
                    Text = "HAZIR",
                    Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#71717A")),
                    FontSize = 11,
                    FontFamily = new FontFamily("Consolas")
                };

                Grid.SetColumn(dot, 0);
                Grid.SetColumn(nameTxt, 1);
                Grid.SetColumn(badgeTxt, 2);
                row.Children.Add(dot);
                row.Children.Add(nameTxt);
                row.Children.Add(badgeTxt);

                _agentIndicators[ag] = (dot, badgeTxt);
                PanelAgentsList.Children.Add(row);
            }
            rightStack.Children.Add(PanelAgentsList);

            rightStack.Children.Add(CreateSectionHeader("SQL SERVER HAFIZA — YAKLAŞAN GÖREVLER"));
            var taskBorder = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#131318")),
                BorderBrush = griSinir,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 4, 0, 14),
                MinHeight = 95
            };
            PanelDbTasks = new StackPanel();
            taskBorder.Child = PanelDbTasks;
            rightStack.Children.Add(taskBorder);

            rightStack.Children.Add(CreateSectionHeader("SQL SERVER TELEMETRİ — SON AJAN LOGLARI"));
            var logBorder = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#131318")),
                BorderBrush = griSinir,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 4, 0, 0),
                MinHeight = 105
            };
            PanelDbLogs = new StackPanel();
            logBorder.Child = PanelDbLogs;
            rightStack.Children.Add(logBorder);

            rightBorder.Child = rightStack;

            rootGrid.Children.Add(leftGrid);
            rootGrid.Children.Add(rightBorder);
            this.Content = rootGrid;
        }

        private TextBlock CreateSectionHeader(string title)
        {
            return new TextBlock
            {
                Text = title,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A1A1AA")),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI"),
                Margin = new Thickness(0, 2, 0, 2)
            };
        }

        private Button CreateQuickButton(string text)
        {
            return new Button
            {
                Content = text,
                Height = 32,
                Padding = new Thickness(14, 0, 14, 0),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CC16161C")),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3F3F46")),
                BorderThickness = new Thickness(1),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI"),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
        }
        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            BtnListen.IsEnabled = false;
            try
            {
                if (!File.Exists(_modelPath))
                {
                    TxtStatus.Text = "Gelişmiş çok dilli ses modeli indiriliyor (466 MB)... Lütfen bekleyin";
                    TxtAura.Text = "AURA: Seni daha net anlayabilmem için gelişmiş ses modelini indiriyorum, bu işlem bir kez yapılacak.";
                    using var modelStream = await WhisperGgmlDownloader.Default.GetGgmlModelAsync(GgmlType.Small);
                    using var fileWriter = File.OpenWrite(_modelPath);
                    await modelStream.CopyToAsync(fileWriter);
                }

                TxtStatus.Text = "Ses motoru yükleniyor...";
                _whisperFactory = WhisperFactory.FromPath(_modelPath);
                _processor = _whisperFactory.CreateBuilder().WithLanguage("tr").Build();

                TxtStatus.Text = "ÇEVRİMİÇİ — 5 UZMAN AJAN & KOKPİT AKTİF";
                BtnListen.IsEnabled = true;

                int saat = DateTime.Now.Hour;
                string selam = saat < 12 ? "Günaydın!" : saat < 18 ? "İyi günler!" : "İyi akşamlar!";
                Speak($"{selam} Bugün nasılsın, kendini nasıl hissediyorsun? Senin için nasıl yardımcı olabilirim?");
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "Hata oluştu";
                TxtAura.Text = $"HATA: {ex.Message}";
            }
        }

        private async Task StartHandsFreeLoopAsync()
        {
            var wakeWords = new List<string> { "aura", "auro", "avra", "avura", "avıra", "ora", "arora", "ura" };

            while (_handsFreeMode)
            {
                var currentProcessor = _processor;
                if (_isListening || currentProcessor == null)
                {
                    await Task.Delay(200);
                    continue;
                }

                while (_waveOut != null && _waveOut.PlaybackState == PlaybackState.Playing)
                {
                    await Task.Delay(150);
                }

                bool isEn = Orchestrator.CurrentLanguage == "en";
                Dispatcher.Invoke(() => TxtStatus.Text = isEn ? "HANDS-FREE: SAY 'AURA'..." : "OTO-DİNLE: 'AURA' DEYİN...");

                string tempWav = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"aura_wake_{Guid.NewGuid()}.wav");
                bool hasVoice = false;

                try
                {
                    await Task.Run(() =>
                    {
                        object fileLock = new object();
                        bool stopped = false;

                        using var waveIn = new WaveInEvent { WaveFormat = new WaveFormat(16000, 1) };
                        using var writer = new WaveFileWriter(tempWav, waveIn.WaveFormat);

                        waveIn.DataAvailable += (s, a) =>
                        {
                            lock (fileLock)
                            {
                                if (stopped) return;
                                writer.Write(a.Buffer, 0, a.BytesRecorded);
                                for (int i = 0; i < a.BytesRecorded; i += 2)
                                {
                                    short sample = BitConverter.ToInt16(a.Buffer, i);
                                    if (Math.Abs(sample) > 1200) hasVoice = true;
                                }
                            }
                        };

                        waveIn.StartRecording();
                        System.Threading.Thread.Sleep(2500);

                        lock (fileLock)
                        {
                            stopped = true;
                        }
                        waveIn.StopRecording();
                    });

                    if (!_handsFreeMode || !hasVoice || _processor == null) continue;

                    string heard = "";
                    using (var fileStream = File.OpenRead(tempWav))
                    {
                        await foreach (var result in currentProcessor.ProcessAsync(fileStream))
                        {
                            heard += result.Text + " ";
                        }
                    }

                    heard = Regex.Replace(heard, @"\([^)]*\)|\[[^\]]*\]", "").Trim();
                    string lowerHeard = heard.ToLower();

                    if (wakeWords.Any(w => lowerHeard.Contains(w)))
                    {
                        string cleanCmd = Regex.Replace(heard, @"(hey\s+)?(aura|auro|avra|avura|avıra|ora|arora|ura)[,\.\!\?\s]*", "", RegexOptions.IgnoreCase).Trim();

                        if (!string.IsNullOrWhiteSpace(cleanCmd) && cleanCmd.Length >= 4)
                        {
                            TxtUser.Text = $"Sen (Sesli): {cleanCmd}";
                            await HandleCommandAsync(cleanCmd);
                        }
                        else
                        {
                            Speak(isEn ? "Listening." : "Dinliyorum.");
                            await Task.Delay(700);
                            BtnListen_Click(this, new RoutedEventArgs());
                        }
                    }
                }
                catch { }
                finally
                {
                    try { if (File.Exists(tempWav)) File.Delete(tempWav); } catch { }
                }
            }
        }
        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            await SendTextCommandAsync();
        }

        private async void TxtCommandInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await SendTextCommandAsync();
            }
        }

        private async Task SendTextCommandAsync()
        {
            string text = TxtCommandInput.Text.Trim();
            if (string.IsNullOrWhiteSpace(text)) return;

            TxtCommandInput.Clear();
            TxtUser.Text = $"Sen: {text}";
            await HandleCommandAsync(text);
        }

        private async void Speak(string message)
        {
            int myVersion = ++_speakVersion;
            TxtAura.Text = $"AURA: {message}";
            try
            {
                _waveOut?.Stop();
                _waveOut?.Dispose();
                _audioReader?.Dispose();

                string langCode = Orchestrator.CurrentLanguage;
                string temizSesMetni = Regex.Replace(message, @"[^\w\s\p{P}ğüşıöçĞÜŞİÖÇ]", "");
                var sentences = temizSesMetni.Split(new List<char> { '.', '!', '?', '\n' }.ToArray(), StringSplitOptions.RemoveEmptyEntries);
                using var http = new HttpClient();
                http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");

                foreach (var sentence in sentences)
                {
                    if (myVersion != _speakVersion) break;

                    string cleanSentence = sentence.Trim();
                    if (string.IsNullOrWhiteSpace(cleanSentence)) continue;

                    string tempMp3 = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"aura_ses_{Guid.NewGuid()}.mp3");
                    string encodedText = Uri.EscapeDataString(cleanSentence);
                    string domain = "translate." + "googleapis.com";
                    string url = $"https://{domain}/translate_tts?ie=UTF-8&q={encodedText}&tl={langCode}&ttsspeed=1.18&client=gtx";

                    byte[] audioBytes = await http.GetByteArrayAsync(url);
                    if (myVersion != _speakVersion) { try { File.Delete(tempMp3); } catch { } break; }

                    await File.WriteAllBytesAsync(tempMp3, audioBytes);

                    _audioReader = new AudioFileReader(tempMp3);
                    _waveOut = new WaveOutEvent();
                    _waveOut.Init(_audioReader);
                    _waveOut.Play();

                    while (_waveOut != null && _waveOut.PlaybackState == PlaybackState.Playing)
                    {
                        if (myVersion != _speakVersion)
                        {
                            _waveOut.Stop();
                            break;
                        }
                        await Task.Delay(50);
                    }

                    _waveOut?.Dispose();
                    _audioReader?.Dispose();
                    try { if (File.Exists(tempMp3)) File.Delete(tempMp3); } catch { }
                }
            }
            catch { }
        }

        private async void BtnListen_Click(object sender, RoutedEventArgs e)
        {
            var currentProcessor = _processor;
            if (_isListening || currentProcessor == null) return;
            _isListening = true;
            bool isEn = Orchestrator.CurrentLanguage == "en";

            BtnListen.IsEnabled = false;
            BtnListen.Content = isEn ? "LISTENING" : "DİNLİYOR";
            BtnListen.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3F3F46"));
            BtnListen.Foreground = Brushes.White;
            TxtStatus.Text = isEn ? "MIC ACTIVE — SPEAK NOW (6 SEC)..." : "MİKROFON AKTİF — KONUŞUN (6 SN)...";

            string tempWav = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aura_record.wav");
            try
            {
                await Task.Run(() =>
                {
                    object recLock = new object();
                    bool recStopped = false;

                    using var waveIn = new WaveInEvent { WaveFormat = new WaveFormat(16000, 1) };
                    using var writer = new WaveFileWriter(tempWav, waveIn.WaveFormat);

                    waveIn.DataAvailable += (s, a) =>
                    {
                        lock (recLock)
                        {
                            if (recStopped) return;
                            writer.Write(a.Buffer, 0, a.BytesRecorded);
                        }
                    };

                    waveIn.StartRecording();
                    System.Threading.Thread.Sleep(6000);

                    lock (recLock)
                    {
                        recStopped = true;
                    }
                    waveIn.StopRecording();
                });

                TxtStatus.Text = isEn ? "ANALYZING AUDIO..." : "SES ANALİZ EDİLİYOR...";
                BtnListen.Content = isEn ? "ANALYZE" : "ANALİZ";

                string recognizedText = "";
                using (var fileStream = File.OpenRead(tempWav))
                {
                    await foreach (var result in currentProcessor.ProcessAsync(fileStream))
                    {
                        recognizedText += result.Text + " ";
                    }
                }

                recognizedText = recognizedText.Trim();
                TxtUser.Text = $"Sen: {recognizedText}";
                await HandleCommandAsync(recognizedText);
            }
            catch (Exception ex) { TxtAura.Text = $"HATA: {ex.Message}"; }
            finally
            {
                if (File.Exists(tempWav)) File.Delete(tempWav);
                bool currentEn = Orchestrator.CurrentLanguage == "en";
                BtnListen.Content = currentEn ? "LISTEN" : "DİNLE";
                BtnListen.Background = Brushes.White;
                BtnListen.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#09090B"));
                TxtStatus.Text = currentEn ? "ONLINE — 5 EXPERT AGENTS & COCKPIT ACTIVE" : "ÇEVRİMİÇİ — 5 UZMAN AJAN & KOKPİT AKTİF";
                BtnListen.IsEnabled = true;
                _isListening = false;
            }
        }

        private async Task HandleCommandAsync(string command)
        {
            bool isEn = Orchestrator.CurrentLanguage == "en";
            if (string.IsNullOrWhiteSpace(command))
            {
                Speak(isEn ? "I couldn't hear you, could you please repeat?" : "Seni duyamadım, lütfen tekrar dener misin?");
                return;
            }
            string k = command.ToLower();

            if (k.Contains("ingilizce") || k.Contains("english") || k.Contains("switch to en"))
            {
                SwitchLanguage("en");
                return;
            }
            if (k.Contains("türkçe") || k.Contains("turkish") || k.Contains("switch to tr"))
            {
                SwitchLanguage("tr");
                return;
            }

            if (k.Contains("youtube")) { Speak(isEn ? "Opening YouTube." : "YouTube açılıyor."); Process.Start(new ProcessStartInfo("https://youtube.com") { UseShellExecute = true }); return; }
            if (k.Contains("google")) { Speak(isEn ? "Opening Google." : "Google açılıyor."); Process.Start(new ProcessStartInfo("https://google.com") { UseShellExecute = true }); return; }
            if (k.Contains("hesap makinesi") || k.Contains("calculator")) { Speak(isEn ? "Launching calculator." : "Hesap makinesi başlatılıyor."); Process.Start(new ProcessStartInfo("calc.exe") { UseShellExecute = true }); return; }
            if (k.Contains("not defteri") || k.Contains("notepad")) { Speak(isEn ? "Opening notepad." : "Not defteri açılıyor."); Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true }); return; }

            TxtStatus.Text = isEn ? "AURA CORE PROCESSING..." : "AURA ÇEKİRDEĞİ DÜŞÜNÜYOR...";
            string agentResponse = await _orchestrator.ProcessCommandAsync(command);
            Speak(agentResponse);
            TxtStatus.Text = isEn ? "ONLINE — 5 EXPERT AGENTS & COCKPIT ACTIVE" : "ÇEVRİMİÇİ — 5 UZMAN AJAN & KOKPİT AKTİF";
        }
    }
}
