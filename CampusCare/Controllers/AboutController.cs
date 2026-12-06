using Microsoft.AspNetCore.Mvc;

namespace CampusCare.Controllers
{
    public class AboutController : Controller
    {
        public IActionResult Index() => View();
    }
}
