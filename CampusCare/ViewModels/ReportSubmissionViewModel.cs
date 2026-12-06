
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CampusCare.ViewModels
{
    public class ReportSubmissionViewModel
    {
        [Required]
        public string Email { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Please select a category.")]
        public int CategoryId { get; set; }

        [Required]
        public string Description { get; set; } = string.Empty;

        // Main area selected by the user
        [Required(ErrorMessage = "Please select an area.")]
        public string Area { get; set; } = string.Empty;

        // Main Academic Building
        public string? Floor { get; set; }
        public string? Wing { get; set; }

        // Ninoy Aquino Library
        public string? LibraryLocation { get; set; }

        // Campus Grounds and Outdoor Areas
        public string? CampusArea { get; set; }

        // Optional additional location details
        public string? Landmark { get; set; }

        // Reporter's information
        [Required]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        public string LastName { get; set; } = string.Empty;

        // Optional legacy fields used by the existing Create page
        public string? StudentNumber { get; set; }

        public string? Location { get; set; }

        // Supporting photos
        public IFormFile? Photo { get; set; }

        public List<IFormFile> Photos { get; set; } = new();

        // Category dropdown options
        public List<SelectListItem> Categories { get; set; } = new();
    }
}
