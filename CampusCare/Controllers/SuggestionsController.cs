using Microsoft.AspNetCore.Mvc;

namespace CampusCare.Controllers
{
    public class SuggestionsController : Controller
    {
        public IActionResult Index() => View();
    }
}
