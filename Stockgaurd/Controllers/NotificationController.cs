using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stockgaurd.Data;
using Stockgaurd.Models;

namespace Stockgaurd.Controllers
{
    [Authorize(Roles = "Admin,Staff")]
    public class NotificationController : Controller
    {
        private readonly MyAppDbContext _context;

        public NotificationController(MyAppDbContext context)
        {
            _context = context;
        }

        // GET: Notification (Get all notifications)
        [HttpGet]
        public async Task<IActionResult> Index(string? filter = null)
        {
            var query = _context.Notifications
                .Include(n => n.ProductBatch)
                    .ThenInclude(b => b!.Product)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter) && !string.Equals(filter, "All", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(filter, "Unread", StringComparison.OrdinalIgnoreCase))
                {
                    query = query.Where(n => !n.IsRead);
                }
                else
                {
                    query = query.Where(n => n.Type == filter);
                }
            }

            var notifications = await query
                .OrderByDescending(n => n.CreatedAt)
                .ThenByDescending(n => n.Id)
                .ToListAsync();

            var allNotifications = await _context.Notifications
                .Select(n => new { n.IsRead })
                .ToListAsync();

            ViewBag.Filter = string.IsNullOrWhiteSpace(filter) ? "All" : filter;
            ViewBag.TotalCount = allNotifications.Count;
            ViewBag.UnreadCount = allNotifications.Count(n => !n.IsRead);

            return View(notifications);
        }

        // POST: Notification/MarkAllAsRead
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllAsRead()
        {
            var unreadNotifications = await _context.Notifications
                .Where(n => !n.IsRead)
                .ToListAsync();

            if (unreadNotifications.Count == 0)
            {
                TempData["Info"] = "All notifications are already marked as read.";
                return RedirectToAction(nameof(Index));
            }

            foreach (var notification in unreadNotifications)
            {
                notification.IsRead = true;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Marked {unreadNotifications.Count} notification(s) as read.";

            return RedirectToAction(nameof(Index));
        }

        // POST: Notification/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var notification = await _context.Notifications.FindAsync(id);
            if (notification == null)
            {
                return NotFound();
            }

            _context.Notifications.Remove(notification);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Notification deleted successfully.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Notification/RefreshAlerts
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RefreshAlerts(int days = 30)
        {
            var created = await SyncBatchAlertsAsync(_context, days);

            if (created > 0)
            {
                TempData["Success"] = $"Generated {created} new alert notification(s) from product batches.";
            }
            else
            {
                TempData["Info"] = "No new expiry or low-stock alerts found.";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Notification/UnreadCount
        [HttpGet]
        public async Task<IActionResult> UnreadCount()
        {
            var count = await _context.Notifications.CountAsync(n => !n.IsRead);
            return Json(new { count });
        }

        // Synchronizes expiry and low-stock notifications from ProductBatches without creating duplicates.
        public static async Task<int> SyncBatchAlertsAsync(MyAppDbContext context, int nearExpiryDays = 30)
        {
            if (nearExpiryDays < 1) nearExpiryDays = 30;

            var today = DateTime.Today;
            var alertDate = today.AddDays(nearExpiryDays);

            var activeBatches = await context.ProductBatches
                .Include(b => b.Product)
                .Where(b => b.Quantity > 0)
                .ToListAsync();

            if (activeBatches.Count == 0)
            {
                return 0;
            }

            var existingKeys = await context.Notifications
                .Where(n => n.ProductBatchId != null)
                .Select(n => new { n.ProductBatchId, n.Type })
                .ToListAsync();

            var keySet = existingKeys
                .Select(x => (x.ProductBatchId!.Value, x.Type))
                .ToHashSet();

            var newNotifications = new List<Notification>();

            foreach (var batch in activeBatches)
            {
                var productName = batch.Product?.ProductName ?? "Product";

                if (batch.ExpiryDate.Date < today && !keySet.Contains((batch.Id, "Expired")))
                {
                    var daysExpired = (today - batch.ExpiryDate.Date).Days;
                    newNotifications.Add(new Notification
                    {
                        Title = $"Expired: {productName}",
                        Message = $"Batch '{batch.BatchNumber}' expired {daysExpired} day(s) ago on {batch.ExpiryDate:dd-MM-yyyy}. Remaining quantity: {batch.Quantity}.",
                        Type = "Expired",
                        IsRead = false,
                        CreatedAt = DateTime.Now,
                        ProductBatchId = batch.Id
                    });
                    keySet.Add((batch.Id, "Expired"));
                }
                else if (batch.ExpiryDate.Date >= today && batch.ExpiryDate.Date <= alertDate && !keySet.Contains((batch.Id, "ExpiringSoon")))
                {
                    var daysRemaining = (batch.ExpiryDate.Date - today).Days;
                    newNotifications.Add(new Notification
                    {
                        Title = $"Nearing Expiry: {productName}",
                        Message = $"Batch '{batch.BatchNumber}' expires in {daysRemaining} day(s) on {batch.ExpiryDate:dd-MM-yyyy}. Remaining quantity: {batch.Quantity}.",
                        Type = "ExpiringSoon",
                        IsRead = false,
                        CreatedAt = DateTime.Now,
                        ProductBatchId = batch.Id
                    });
                    keySet.Add((batch.Id, "ExpiringSoon"));
                }

                if (batch.Quantity <= batch.MinimumStockLevel && !keySet.Contains((batch.Id, "LowStock")))
                {
                    newNotifications.Add(new Notification
                    {
                        Title = $"Low Stock: {productName}",
                        Message = $"Batch '{batch.BatchNumber}' has {batch.Quantity} unit(s) left (minimum level: {batch.MinimumStockLevel}).",
                        Type = "LowStock",
                        IsRead = false,
                        CreatedAt = DateTime.Now,
                        ProductBatchId = batch.Id
                    });
                    keySet.Add((batch.Id, "LowStock"));
                }
            }

            if (newNotifications.Count > 0)
            {
                context.Notifications.AddRange(newNotifications);
                await context.SaveChangesAsync();
            }

            return newNotifications.Count;
        }
    }
}
