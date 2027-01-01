
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Stockgaurd.Data;
using Stockgaurd.Models;

namespace Stockgaurd.Controllers
{
    [Authorize(Roles = "Admin,Staff")]
    public class ProductBatchController : Controller
    {
        private readonly MyAppDbContext _context;

        public ProductBatchController(MyAppDbContext context)
        {
            _context = context;
        }

        // GET: ProductBatch/Create
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await LoadProducts();

            return View();
        }

        // POST: ProductBatch/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProductBatch batch)
        {
            // Check product exists
            bool productExists = await _context.Products
                .AnyAsync(p => p.Id == batch.ProductId);

            if (!productExists)
            {
                ModelState.AddModelError(
                    "ProductId", "Please select a valid product.");
            }

            // Validate manufacturing and expiry dates
            if (batch.ExpiryDate.Date <= batch.ManufacturingDate.Date)
            {
                ModelState.AddModelError(
                    "ExpiryDate",
                    "Expiry date must be after manufacturing date.");
            }

            if (ModelState.IsValid)
            {
                _context.ProductBatches.Add(batch);

                await _context.SaveChangesAsync();

                TempData["Success"] = "Product batch added successfully!";

                return RedirectToAction(nameof(Index));
            }

            await LoadProducts();

            return View(batch);
        }

        // Load products into dropdown
        private async Task LoadProducts()
        {
            ViewBag.Products = new SelectList(
                await _context.Products.ToListAsync(),
                "Id",
                "ProductName"
            );
        }

        // GET: ProductBatch
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var batches = await _context.ProductBatches
                .Include(b => b.Product)
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

            return View(batches);
        }


        // GET: ProductBatch/Details/1
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var batch = await _context.ProductBatches
                .Include(b => b.Product)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (batch == null)
            {
                return NotFound();
            }

            return View(batch);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var batch = await _context.ProductBatches
                .FindAsync(id);

            if (batch == null)
            {
                return NotFound();
            }

            await LoadProducts();

            return View(batch);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProductBatch batch)
        {
            if (id != batch.Id)
            {
                return BadRequest();
            }

            bool productExists = await _context.Products
                .AnyAsync(p => p.Id == batch.ProductId);

            if (!productExists)
            {
                ModelState.AddModelError(
                    "ProductId",
                    "Please select a valid product.");
            }

            if (batch.ExpiryDate.Date <= batch.ManufacturingDate.Date)
            {
                ModelState.AddModelError(
                    "ExpiryDate",
                    "Expiry date must be after manufacturing date.");
            }

            if (!ModelState.IsValid)
            {
                await LoadProducts();
                return View(batch);
            }

            var existingBatch = await _context.ProductBatches
                .FindAsync(id);

            if (existingBatch == null)
            {
                return NotFound();
            }

            existingBatch.ProductId = batch.ProductId;
            existingBatch.BatchNumber = batch.BatchNumber;
            existingBatch.ManufacturingDate = batch.ManufacturingDate;
            existingBatch.ExpiryDate = batch.ExpiryDate;
            existingBatch.Quantity = batch.Quantity;
            existingBatch.CostPrice = batch.CostPrice;
            existingBatch.MinimumStockLevel = batch.MinimumStockLevel;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Batch updated successfully!";

            return RedirectToAction(nameof(Index));
        }


        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var batch = await _context.ProductBatches
                .Include(b => b.Product)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (batch == null)
            {
                return NotFound();
            }

            return View(batch);
        }


        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var batch = await _context.ProductBatches
                .FindAsync(id);

            if (batch == null)
            {
                return NotFound();
            }

            _context.ProductBatches.Remove(batch);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Product batch deleted successfully!";

            return RedirectToAction(nameof(Index));
        }
        [HttpGet]
        public async Task<IActionResult> SoonToExpire()
        {
            var today = DateTime.Today;
            var alertDate = today.AddDays(30);

            var batches = await _context.ProductBatches
                .Include(b => b.Product)
                .Where(b => b.ExpiryDate >= today &&
                            b.ExpiryDate <= alertDate &&
                            b.Quantity > 0)
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

            return View(batches);
        }
        [HttpGet]
        public async Task<IActionResult> ExpiredBatches()
        {
            var today = DateTime.Today;

            var batches = await _context.ProductBatches
                .Include(b => b.Product)
                .Where(b => b.ExpiryDate < today &&
                            b.Quantity > 0)
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

            return View(batches);
        }
        [HttpGet]
        public async Task<IActionResult> LowStockBatches()
        {
            var batches = await _context.ProductBatches
                .Include(b => b.Product)
                .Where(b => b.Quantity <= b.MinimumStockLevel)
                .OrderBy(b => b.Quantity)
                .ToListAsync();

            return View(batches);
        }
        [HttpGet]
        public async Task<IActionResult> Search(string searchTerm)
        {
            var batches = _context.ProductBatches
                .Include(b => b.Product)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                batches = batches.Where(b =>
                    b.BatchNumber.Contains(searchTerm) ||
                    (b.Product != null &&
                     b.Product.ProductName.Contains(searchTerm)));
            }

            var result = await batches
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

            ViewBag.SearchTerm = searchTerm;

            return View(result);
        }

    }
}
