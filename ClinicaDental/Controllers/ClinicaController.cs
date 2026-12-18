using Microsoft.AspNetCore.Mvc;
using ClinicaDental.Models;

namespace ClinicaDental.Controllers
{
    public class ClinicaController : Controller
    {
        private readonly ClinicaDbContext _context;

        public ClinicaController(ClinicaDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }
    }
}