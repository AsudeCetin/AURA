using System;
using System.ComponentModel.DataAnnotations;

namespace AURA.Models
{
    public class TaskItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Title { get; set; } = string.Empty;

        public string Category { get; set; } = "General";

        public DateTime ScheduledTime { get; set; }

        public bool IsNotified { get; set; } = false;

        public bool IsCompleted { get; set; } = false;
    }
}
