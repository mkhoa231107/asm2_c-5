using ASM1.Data;
using ASM1.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ASM1.Controllers
{
    public class ProductController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ProductController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Danh sách sản phẩm - Ai cũng xem được
        public async Task<IActionResult> Index(string searchString, int? categoryId, string sortOrder)
        {
            // Truyền sort order cho view
            ViewBag.CurrentSort = sortOrder;
            ViewBag.NameSortParam = string.IsNullOrEmpty(sortOrder) ? "name_desc" : "";
            ViewBag.PriceSortParam = sortOrder == "price" ? "price_desc" : "price";

            // Lấy danh sách sản phẩm kèm category
            var products = _context.Products
                .Include(p => p.Category)
                .AsQueryable();

            // Tìm kiếm theo tên sản phẩm
            if (!string.IsNullOrEmpty(searchString))
            {
                searchString = searchString.Trim();
                products = products.Where(p => p.ProductName.Contains(searchString) ||
                                             p.Description.Contains(searchString));
            }

            // Lọc theo category
            if (categoryId.HasValue && categoryId.Value > 0)
            {
                products = products.Where(p => p.CategoryId == categoryId);
            }

            // Sắp xếp
            products = sortOrder switch
            {
                "name_desc" => products.OrderByDescending(p => p.ProductName),
                "price" => products.OrderBy(p => p.Price),
                "price_desc" => products.OrderByDescending(p => p.Price),
                _ => products.OrderBy(p => p.ProductName)
            };

            // Load danh sách categories cho dropdown
            ViewBag.Categories = await _context.Categories
                .OrderBy(c => c.CategoryName)
                .ToListAsync();

            // Truyền giá trị search về view
            ViewBag.SearchString = searchString;
            ViewBag.CategoryId = categoryId;

            return View(await products.ToListAsync());
        }

        // Chi tiết sản phẩm - Ai cũng xem được
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(m => m.ProductId == id);

            if (product == null)
            {
                return NotFound();
            }

            return View(product);
        }
    }
}
