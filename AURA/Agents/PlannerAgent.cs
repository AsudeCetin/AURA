using System;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using AURA.Core;
using AURA.Models;

namespace AURA.Agents
{
    public class PlannerAgent : IAgent
    {
        private readonly OllamaService _brain;

        public string AgentName => "PlannerAgent";
        public string Description => "Ders, toplantı, günlük iş listesi ekler, planları listeler ve zamanı gelince hatırlatır.";

        public PlannerAgent()
        {
            _brain = new OllamaService();
        }

        public async Task<string> ExecuteTaskAsync(string userCommand)
        {
            string k = userCommand.ToLower();

            // 1. Mevcut planı veya iş listesini sorgulamas
            if (k.Contains("neler var") || k.Contains("listele") || k.Contains("planım") || k.Contains("görevler") || k.Contains("program") || k.Contains("iş listesi"))
            {
                return await GetTodayTasksAsync();
            }

            // 2. Yeni görev/ders/toplantı ekliyorsa 
            string prompt =
                $"Şu anki tarih ve saat: {DateTime.Now:yyyy-MM-dd HH:mm}.\n" +
                "Kullanıcının cümlesinden görevin başlığını, kategorisini (Lesson, Meeting veya Personal) ve tarih-saatini çıkar.\n" +
                "KURAL: SADECE aşağıdaki JSON formatında cevap ver, başka hiçbir kelime yazma:\n" +
                "{\"Title\": \"görev adı\", \"Category\": \"Lesson\", \"ScheduledTime\": \"2026-12-26 18:00\"}";

            string jsonResponse = await _brain.AskBrainAsync(prompt, userCommand);

            try
            {
                int start = jsonResponse.IndexOf('{');
                int end = jsonResponse.LastIndexOf('}');
                if (start != -1 && end != -1)
                {
                    jsonResponse = jsonResponse.Substring(start, end - start + 1);
                }

                var newTask = JsonSerializer.Deserialize<TaskItem>(jsonResponse, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (newTask != null && !string.IsNullOrWhiteSpace(newTask.Title))
                {
                    using var db = new AuraDbContext();
                    db.TaskItems.Add(newTask);
                    await db.SaveChangesAsync();

                    return $"{newTask.ScheduledTime:dd MMMM HH:mm} tarihine '{newTask.Title}' kaydını planına ekledim.";
                }
            }
            catch
            {
                using var db = new AuraDbContext();
                db.TaskItems.Add(new TaskItem
                {
                    Title = userCommand,
                    Category = "Personal",
                    ScheduledTime = DateTime.Now.AddMinutes(1) //test için
                });
                await db.SaveChangesAsync();
                return "Notunu aldım ve 1 dakika sonrasına sesli hatırlatıcı olarak planına ekledim.";
            }

            return "Planlama isteğini tam anlayamadım, saat belirterek tekrar söyler misin?";
        }

        private async Task<string> GetTodayTasksAsync()
        {
            using var db = new AuraDbContext();
            var upcomingTasks = await db.TaskItems
                .Where(t => !t.IsCompleted && t.ScheduledTime >= DateTime.Now.AddHours(-2))
                .OrderBy(t => t.ScheduledTime)
                .ToListAsync();

            if (!upcomingTasks.Any())
            {
                return "Şu an kayıtlı bekleyen bir dersin veya toplantın görünmüyor.";
            }

            StringBuilder sb = new StringBuilder("Günlük iş listen ve yaklaşan planların şunlar: ");
            foreach (var task in upcomingTasks)
            {
                sb.Append($"{task.ScheduledTime:HH:mm} saatinde {task.Title}. ");
            }
            return sb.ToString();
        }
    }
}
