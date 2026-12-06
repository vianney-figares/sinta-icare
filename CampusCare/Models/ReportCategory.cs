using System.ComponentModel.DataAnnotations;

namespace CampusCare.Models
{
    public class ReportCategory
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public ICollection<Report> Reports { get; set; } = new List<Report>();
    }
}