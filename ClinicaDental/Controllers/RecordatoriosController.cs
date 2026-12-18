using Microsoft.AspNetCore.Mvc;
using ClinicaDental.Models;

namespace ClinicaDental.Controllers
{
    public class RecordatoriosController : Controller
    {
        private readonly ClinicaDbContext _context;

        public RecordatoriosController(ClinicaDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }
    }
}