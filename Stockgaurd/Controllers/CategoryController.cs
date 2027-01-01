using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Stockgaurd.Data;
using Stockguard.Models;
using System.Linq;
using System.Threading.Tasks;

namespace Stockguard.Controllers
{
    // Only Admin and Staff can access this controller
    [Authorize(Roles = "Admin,Staff")]
    public class CategoryController : Controller
    {
        private readonly MyAppDbContext _context;

        public CategoryController(MyAppDbContext context)
        {
            _context = context;
        }

        // 1. Get All Categories and Search Category
        // Admin and Staff
        [HttpGet]
        public async Task<IActionResult> Index(string name)
        {
            var categories = _context.Categories.AsQueryable();

            if (!string.IsNullOrWhiteSpace(name))
            {
                categories = categories.Where(
                    c => c.CategoryName.Contains(name));
            }

            return View(await categories.ToListAsync());
        }

        // 2. Display Add Category Page
        // Only Admin
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // 3. Add Category
        // Only Admin
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("CategoryName")] Category category)
        {
            if (!ModelState.IsValid)
            {
                return View(category);
            }

            category.CategoryName = category.CategoryName.Trim();

            bool exists = await _context.Categories.AnyAsync(
                c => c.CategoryName == category.CategoryName);

            if (exists)
            {
                ModelState.AddModelError(
                    "CategoryName",
                    "Category already exists");

                return View(category);
            }

            _context.Categories.Add(category);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // 4. Display Update Category Page
        // Only Admin
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var category =
                await _context.Categories.FindAsync(id);

            if (category == null)
            {
                return NotFound();
            }

            return View(category);
        }

        // 5. Update Category
        // Only Admin
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, [Bind("CategoryName")] Category category)
        {
            var existingCategory =
                await _context.Categories.FindAsync(id);

            if (existingCategory == null)
            {
                return NotFound();
            }

            category.CategoryId = id;

            if (!ModelState.IsValid)
            {
                return View(category);
            }

            category.CategoryName = category.CategoryName.Trim();

            bool exists = await _context.Categories.AnyAsync(
                c => c.CategoryName == category.CategoryName
                && c.CategoryId != id);

            if (exists)
            {
                ModelState.AddModelError(
                    "CategoryName",
                    "Category already exists");

                return View(category);
            }

            existingCategory.CategoryName =
                category.CategoryName;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // 6. Display Delete Confirmation Page
        // Only Admin
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var category =
                await _context.Categories.FindAsync(id);

            if (category == null)
            {
                return NotFound();
            }

            return View(category);
        }

        // 7. Delete Category
        // Only Admin
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var category =
                await _context.Categories.FindAsync(id);

            if (category == null)
            {
                return NotFound();
            }

            try
            {
                _context.Categories.Remove(category);

                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    "",
                    "Unable to delete this category.");

                return View("Delete", category);
            }

            return RedirectToAction(nameof(Index));
        }

        // 8. Get Category By ID
        // Admin and Staff
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var category =
                await _context.Categories.FindAsync(id);

            if (category == null)
            {
                return NotFound();
            }

            return View(category);
        }
    }
}