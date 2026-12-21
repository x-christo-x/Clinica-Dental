using Microsoft.AspNetCore.Mvc;
using ClinicaDental.Models;

namespace ClinicaDental.Controllers
{
    public class RecepcionController : Controller
    {
        private readonly ClinicaDbContext _context;

        public RecepcionController(ClinicaDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return RedirectToAction("Dashboard", "Home");
        }
    }
}
