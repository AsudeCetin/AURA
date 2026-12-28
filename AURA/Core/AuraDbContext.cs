using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using AURA.Models;

namespace AURA.Core
{
    public class AuraDbContext : DbContext
    {
        public DbSet<TaskItem> TaskItems { get; set; }
        public DbSet<AgentLog> AgentLogs { get; set; }

        public AuraDbContext()
        {
            Database.EnsureCreated();

            if (!TaskItems.Any())
            {
                TaskItems.AddRange(
                    new TaskItem
                    {
                        Title = "Sabah Kahve Molası & Gündem Özeti",
                        ScheduledTime = DateTime.Now.AddHours(1),
                        IsNotified = false,
                        IsCompleted = false,
                        Category = "General"
                    },
                    new TaskItem
                    {
                        Title = "Yapay Zeka Multi-Agent Proje Sunumu",
                        ScheduledTime = DateTime.Now.AddHours(3),
                        IsNotified = false,
                        IsCompleted = false,
                        Category = "General"
                    },
                    new TaskItem
                    {
                        Title = "Günlük Otonom Instagram AI İçerik Paylaşımı",
                        ScheduledTime = DateTime.Now.AddHours(4),
                        IsNotified = false,
                        IsCompleted = false,
                        Category = "InstagramDaily"
                    },
                    new TaskItem
                    {
                        Title = "Zeynep ile Lara Sahilinde Akşam Yemeği",
                        ScheduledTime = DateTime.Now.AddHours(6),
                        IsNotified = false,
                        IsCompleted = false,
                        Category = "General"
                    },
                    new TaskItem
                    {
                        Title = "Akşam Yürüyüşü & 30 Sayfa Kitap Okuma",
                        ScheduledTime = DateTime.Now.AddHours(8),
                        IsNotified = false,
                        IsCompleted = false,
                        Category = "General"
                    }
                );

                AgentLogs.AddRange(
                    new AgentLog
                    {
                        AgentName = "CoreKernel",
                        ActionSummary = "A.U.R.A. Multi-Agent OS çekirdeği başlatıldı (5 Uzman Ajan Aktif).",
                        CreatedAt = DateTime.Now.AddMinutes(-5)
                    },
                    new AgentLog
                    {
                        AgentName = "PlannerAgent",
                        ActionSummary = "İş, sosyal yaşam ve günlük rutin ajandası senkronize edildi.",
                        CreatedAt = DateTime.Now.AddMinutes(-3)
                    },
                    new AgentLog
                    {
                        AgentName = "HumanInTheLoop",
                        ActionSummary = "Dış dünya güvenlik ve onay protokolleri devreye alındı.",
                        CreatedAt = DateTime.Now.AddMinutes(-1)
                    }
                );

                SaveChanges();
            }
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlServer(@"Server=.\SQLEXPRESS;Database=AuraDb;Trusted_Connection=True;TrustServerCertificate=True;");
        }
    }
}
