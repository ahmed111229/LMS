using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;

namespace LMS.Areas.Student.Controllers
{
    [Area("Student")]
    [Authorize(Roles = "Student")]
    public class CertificatesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public CertificatesController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = int.Parse(_userManager.GetUserId(User)!);
            var certificates = await _db.Certificates
                .Where(c => c.StudentId == userId)
                .OrderByDescending(c => c.IssuedAt)
                .Include(c => c.Course)
                .ToListAsync();

            ViewBag.Certificates = certificates;
            ViewBag.TotalCertificates = certificates.Count;
            ViewBag.ValidCertificates = certificates.Count(c => c.Status == CertificateStatus.Valid);
            ViewBag.PageTitle = "الشهادات";
            return View();
        }
    }
}
