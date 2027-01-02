using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stockgaurd.Data;

namespace Stockgaurd.Controllers
{
    [Authorize(Roles = "Admin,Staff")]
    public class ExpiryController : Controller
    {
        private readonly MyAppDbContext _context;

        public ExpiryController(MyAppDbContext context)
        {
            _context = context;
        }

        // GET: Expiry (Get all expiry records)
        [HttpGet]
        public async Task<IActionResult> Index(int days = 30)
        {
            days = NormalizeDays(days);
            var today = DateTime.Today;
            var alertDate = today.AddDays(days);

            await NotificationController.SyncBatchAlertsAsync(_context, days);

            var records = await _context.ProductBatches
                .Include(b => b.Product)
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

            ViewBag.Days = days;
            ViewBag.TotalRecords = records.Count;
            ViewBag.ExpiredCount = records.Count(b => b.ExpiryDate.Date < today && b.Quantity > 0);
            ViewBag.NearingExpiryCount = records.Count(b => b.ExpiryDate.Date >= today && b.ExpiryDate.Date <= alertDate && b.Quantity > 0);
            ViewBag.ValidCount = records.Count(b => b.ExpiryDate.Date > alertDate && b.Quantity > 0);
            ViewBag.OutOfStockCount = records.Count(b => b.Quantity == 0);

            return View(records);
        }

        // GET: Expiry/NearingExpiry (Get products nearing expiry)
        [HttpGet]
        public async Task<IActionResult> NearingExpiry(int days = 30)
        {
            days = NormalizeDays(days);
            var today = DateTime.Today;
            var alertDate = today.AddDays(days);

            await NotificationController.SyncBatchAlertsAsync(_context, days);

            var batches = await _context.ProductBatches
                .Include(b => b.Product)
                .Where(b => b.ExpiryDate >= today &&
                            b.ExpiryDate <= alertDate &&
                            b.Quantity > 0)
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

            ViewBag.Days = days;
            ViewBag.TotalUnitsAtRisk = batches.Sum(b => b.Quantity);
            ViewBag.TotalValueAtRisk = batches.Sum(b => b.Quantity * b.CostPrice);

            return View(batches);
        }

        // GET: Expiry/Expired (Get expired products)
        [HttpGet]
        public async Task<IActionResult> Expired()
        {
            var today = DateTime.Today;

            await NotificationController.SyncBatchAlertsAsync(_context);

            var batches = await _context.ProductBatches
                .Include(b => b.Product)
                .Where(b => b.ExpiryDate < today && b.Quantity > 0)
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

            ViewBag.TotalExpiredUnits = batches.Sum(b => b.Quantity);
            ViewBag.TotalExpiredValue = batches.Sum(b => b.Quantity * b.CostPrice);

            return View(batches);
        }

        private static int NormalizeDays(int days)
        {
            if (days < 1) return 30;
            if (days > 365) return 365;
            return days;
        }
    }
}
