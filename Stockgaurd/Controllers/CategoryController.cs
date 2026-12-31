using Microsoft.AspNetCore.Mvc;
using Stockgaurd.Data;
using Stockguard.Models;
using Microsoft.EntityFrameworkCore;
namespace Stockguard.Controllers
{

    [Route("api/[controller]")]
    [ApiController]
    public class CategoryController : ControllerBase
    {
        private readonly MyAppDbContext _context;

        public CategoryController(MyAppDbContext context)
        {
            _context = context;
        }

        // 1. Add Category
        [HttpPost]
        public async Task<IActionResult> AddCategory(Category category)
        {
            bool exists = await _context.Categories.
                AnyAsync(c=>c.CategoryName== category.CategoryName);
            if(exists){
                return Conflict("Category already exists");
            }

            //Add Category
            _context.Categories.Add(category);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Category added successfully",
                data = category
            });
        }

        // 2. Get All Categories
        [HttpGet]
        public async Task<IActionResult> GetAllCategories()
        {
            var categories = await _context.Categories.ToListAsync();

            return Ok(categories);
        }

        // 3. Update Category
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateCategory(
            int id, Category category)
        {
            var existingCategory =
                await _context.Categories.FindAsync(id);

            if (existingCategory == null)
            {
                return NotFound("Category not found");
            }

            existingCategory.CategoryName = category.CategoryName;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Category updated successfully",
                data = existingCategory
            });
        }

        // 4. Delete Category
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var category = await _context.Categories.FindAsync(id);

            if (category == null)
            {
                return NotFound("Category not found");
            }

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            return Ok("Category deleted successfully");
        }

        // 5. Search Category
        [HttpGet("search")]
        public async Task<IActionResult> SearchCategory(string name)
        {
            var categories = await _context.Categories
                .Where(c => c.CategoryName.Contains(name))
                .ToListAsync();

            return Ok(categories);
        }

        [HttpGet ("{id}") ]
        public async Task<IActionResult> GetCategoryId(int id)
        {
                 var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound("Category  Not Found");

            }
            return Ok(category);
        }

    }
}
