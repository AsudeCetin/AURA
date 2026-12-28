using System;
using System.ComponentModel.DataAnnotations;

namespace AURA.Models
{
    public class AgentLog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string AgentName { get; set; } = string.Empty;

        public string ActionSummary { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
