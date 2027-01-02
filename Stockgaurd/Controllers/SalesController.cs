using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Stockgaurd.Data;
using Stockgaurd.Models;

namespace Stockgaurd.Controllers
{
    [Authorize(Roles = "Admin,Staff")]
    public class SalesController : Controller
    {
        private readonly MyAppDbContext _context;

        public SalesController(MyAppDbContext context)
        {
            _context = context;
        }

        // GET: Sales (Get all sales)
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var sales = await _context.Sales
                .Include(s => s.Product)
                .Include(s => s.ProductBatch)
                .OrderByDescending(s => s.SaleDate)
                .ThenByDescending(s => s.Id)
                .ToListAsync();

            ViewBag.TotalSales = sales.Count;
            ViewBag.CompletedCount = sales.Count(s => s.Status == "Completed");
            ViewBag.CancelledCount = sales.Count(s => s.Status == "Cancelled");
            ViewBag.TotalRevenue = sales
                .Where(s => s.Status == "Completed")
                .Sum(s => s.TotalAmount);

            return View(sales);
        }

        // GET: Sales/TodaysSales (Get today's sales)
        [HttpGet]
        public async Task<IActionResult> TodaysSales()
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);

            var sales = await _context.Sales
                .Include(s => s.Product)
                .Include(s => s.ProductBatch)
                .Where(s => s.SaleDate >= today && s.SaleDate < tomorrow)
                .OrderByDescending(s => s.SaleDate)
                .ThenByDescending(s => s.Id)
                .ToListAsync();

            ViewBag.TodayDate = today;
            ViewBag.TotalSales = sales.Count;
            ViewBag.CompletedCount = sales.Count(s => s.Status == "Completed");
            ViewBag.CancelledCount = sales.Count(s => s.Status == "Cancelled");
            ViewBag.UnitsSold = sales
                .Where(s => s.Status == "Completed")
                .Sum(s => s.Quantity);
            ViewBag.TotalRevenue = sales
                .Where(s => s.Status == "Completed")
                .Sum(s => s.TotalAmount);

            return View(sales);
        }

        // GET: Sales/Create
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await LoadDropdownsAsync();
            return View(new Sale { Quantity = 1 });
        }

        // POST: Sales/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("ProductId,ProductBatchId,Quantity,UnitPrice,CustomerName,Notes")] Sale sale)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == sale.ProductId);

            if (product == null)
            {
                ModelState.AddModelError("ProductId", "Please select a valid product.");
            }

            ProductBatch? batch = null;
            if (sale.ProductBatchId.HasValue)
            {
                batch = await _context.ProductBatches
                    .FirstOrDefaultAsync(b => b.Id == sale.ProductBatchId.Value);

                if (batch == null)
                {
                    ModelState.AddModelError("ProductBatchId", "Selected batch does not exist.");
                }
                else if (product != null && batch.ProductId != product.Id)
                {
                    ModelState.AddModelError("ProductBatchId", "Selected batch does not belong to the chosen product.");
                }
                else if (batch.ExpiryDate.Date < DateTime.Today)
                {
                    ModelState.AddModelError("ProductBatchId", $"Batch '{batch.BatchNumber}' is expired and cannot be sold.");
                }
                else if (batch.Quantity < sale.Quantity)
                {
                    ModelState.AddModelError("Quantity", $"Insufficient stock in batch '{batch.BatchNumber}'. Available: {batch.Quantity}.");
                }
            }
            else if (product != null && product.Quantity < sale.Quantity)
            {
                ModelState.AddModelError("Quantity", $"Insufficient product stock for '{product.ProductName}'. Available: {product.Quantity}.");
            }

            if (sale.UnitPrice <= 0 && product != null)
            {
                sale.UnitPrice = product.Price;
                ModelState.Remove("UnitPrice");
            }

            if (!ModelState.IsValid)
            {
                await LoadDropdownsAsync();
                return View(sale);
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // Always calculate authoritative values server-side
                sale.TotalAmount = sale.Quantity * sale.UnitPrice;
                sale.SaleDate = DateTime.Now;
                sale.Status = "Completed";
                sale.CancelledAt = null;
                sale.CustomerName = string.IsNullOrWhiteSpace(sale.CustomerName) ? null : sale.CustomerName.Trim();
                sale.Notes = string.IsNullOrWhiteSpace(sale.Notes) ? null : sale.Notes.Trim();

                string stockSourceText;
                if (batch != null)
                {
                    batch.Quantity -= sale.Quantity;
                    stockSourceText = $"Batch {batch.BatchNumber} remaining stock: {batch.Quantity}.";

                    if (batch.Quantity <= batch.MinimumStockLevel)
                    {
                        _context.Notifications.Add(new Notification
                        {
                            Title = $"Low Stock: {product!.ProductName}",
                            Message = $"Batch '{batch.BatchNumber}' of {product.ProductName} has {batch.Quantity} unit(s) left (minimum level: {batch.MinimumStockLevel}).",
                            Type = "LowStock",
                            IsRead = false,
                            CreatedAt = DateTime.Now,
                            ProductBatchId = batch.Id
                        });
                    }
                }
                else
                {
                    product!.Quantity -= sale.Quantity;
                    stockSourceText = $"Product remaining stock: {product.Quantity}.";
                }

                _context.Sales.Add(sale);

                _context.Notifications.Add(new Notification
                {
                    Title = $"Sale Recorded: {product!.ProductName}",
                    Message = $"Sold {sale.Quantity} unit(s) of {product.ProductName} for {sale.TotalAmount:C}. {stockSourceText}",
                    Type = "Sale",
                    IsRead = false,
                    CreatedAt = DateTime.Now,
                    ProductBatchId = batch?.Id
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = $"Sale #{sale.Id} created successfully for {product.ProductName} ({sale.Quantity} x {sale.UnitPrice:C} = {sale.TotalAmount:C}).";
                return RedirectToAction(nameof(Index));
            }
            catch
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, "An error occurred while saving the sale. Please try again.");
                await LoadDropdownsAsync();
                return View(sale);
            }
        }

        // POST: Sales/Cancel/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, string? returnTo = null)
        {
            var sale = await _context.Sales
                .Include(s => s.Product)
                .Include(s => s.ProductBatch)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (sale == null)
            {
                return NotFound();
            }

            if (sale.Status == "Cancelled")
            {
                TempData["Error"] = $"Sale #{sale.Id} is already cancelled.";
                return RedirectBack(returnTo);
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                sale.Status = "Cancelled";
                sale.CancelledAt = DateTime.Now;

                string restoreNote;
                if (sale.ProductBatch != null)
                {
                    sale.ProductBatch.Quantity += sale.Quantity;
                    restoreNote = $"Restored {sale.Quantity} unit(s) to batch '{sale.ProductBatch.BatchNumber}' (new qty: {sale.ProductBatch.Quantity}).";
                }
                else if (sale.Product != null)
                {
                    sale.Product.Quantity += sale.Quantity;
                    restoreNote = $"Restored {sale.Quantity} unit(s) to product '{sale.Product.ProductName}' (new qty: {sale.Product.Quantity}).";
                }
                else
                {
                    restoreNote = "Original stock record is no longer available to restore.";
                }

                _context.Notifications.Add(new Notification
                {
                    Title = $"Sale #{sale.Id} Cancelled",
                    Message = $"Cancelled sale of {sale.Quantity} unit(s) of {sale.Product?.ProductName ?? "Product"} ({sale.TotalAmount:C}). {restoreNote}",
                    Type = "Sale",
                    IsRead = false,
                    CreatedAt = DateTime.Now,
                    ProductBatchId = sale.ProductBatchId
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = $"Sale #{sale.Id} cancelled successfully. {restoreNote}";
            }
            catch
            {
                await transaction.RollbackAsync();
                TempData["Error"] = $"Unable to cancel Sale #{sale.Id}. Please try again.";
            }

            return RedirectBack(returnTo);
        }

        private IActionResult RedirectBack(string? returnTo)
        {
            if (string.Equals(returnTo, "TodaysSales", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction(nameof(TodaysSales));
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task LoadDropdownsAsync()
        {
            var products = await _context.Products
                .OrderBy(p => p.ProductName)
                .ToListAsync();

            var activeBatches = await _context.ProductBatches
                .Include(b => b.Product)
                .Where(b => b.Quantity > 0 && b.ExpiryDate >= DateTime.Today)
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

            ViewBag.Products = products.Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = $"{p.ProductName} (Price: {p.Price:C}, Stock: {p.Quantity})"
            }).ToList();

            ViewBag.ProductPrices = products.ToDictionary(p => p.Id, p => p.Price);

            ViewBag.Batches = activeBatches.Select(b => new
            {
                b.Id,
                b.ProductId,
                Label = $"{b.BatchNumber} - {b.Product?.ProductName} (Qty: {b.Quantity}, Exp: {b.ExpiryDate:dd-MM-yyyy})"
            }).ToList();
        }
    }
}
