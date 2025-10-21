using ASM1.Data;
using ASM1.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASM1.Controllers
{
    [Authorize] // Phải đăng nhập
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CartController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Xem giỏ hàng
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            var cartItems = await _context.CartItems
                .Where(c => c.UserId == userId)
                .Include(c => c.Product)
                .ToListAsync();

            return View(cartItems);
        }

        // Thêm sản phẩm vào giỏ hàng - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
        {
            if (User?.Identity?.IsAuthenticated != true)
            {
                TempData["Error"] = "Bạn phải đăng nhập để thêm sản phẩm vào giỏ hàng!";
                return RedirectToAction("Login", "Account");
            }

            var product = await _context.Products.FindAsync(productId);
            if (product == null)
            {
                TempData["Error"] = "Sản phẩm không tồn tại!";
                return RedirectToAction("Index", "Product");
            }

            if (quantity <= 0)
            {
                TempData["Error"] = "Số lượng phải lớn hơn 0!";
                return RedirectToAction("Details", "Product", new { id = productId });
            }

            var userId = _userManager.GetUserId(User);
            Console.WriteLine($"UserId: {userId}"); // Log để debug
            if (string.IsNullOrEmpty(userId))
            {
                TempData["Error"] = "Không thể xác định tài khoản người dùng của bạn!";
                return RedirectToAction("Index", "Product");
            }

            // Kiểm tra xem UserId có tồn tại trong AspNetUsers không
            var userExists = await _context.Users.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                TempData["Error"] = "Tài khoản người dùng không tồn tại trong hệ thống!";
                return RedirectToAction("Index", "Product");
            }

            var existingCartItem = await _context.CartItems
                .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

            if (existingCartItem != null)
            {
                var newQuantity = existingCartItem.Quantity + quantity;
                if (product.Stock < newQuantity)
                {
                    TempData["Error"] = "Số lượng trong kho không đủ!";
                    return RedirectToAction(nameof(Index));
                }
                existingCartItem.Quantity = newQuantity;
            }
            else
            {
                if (product.Stock < quantity)
                {
                    TempData["Error"] = "Số lượng trong kho không đủ!";
                    return RedirectToAction("Details", "Product", new { id = productId });
                }

                var cartItem = new CartItem
                {
                    UserId = userId,
                    ProductId = productId,
                    Quantity = quantity,
                    AddedDate = DateTime.Now
                };
                _context.CartItems.Add(cartItem);
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã thêm sản phẩm vào giỏ hàng!";
            return RedirectToAction(nameof(Index));
        }

        // Cập nhật số lượng sản phẩm trong giỏ hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(int cartItemId, int quantity)
        {
            var userId = _userManager.GetUserId(User);

            var cartItem = await _context.CartItems
                .Include(c => c.Product)
                .FirstOrDefaultAsync(c => c.CartItemId == cartItemId && c.UserId == userId);

            if (cartItem == null)
            {
                return NotFound();
            }

            if (quantity <= 0)
            {
                TempData["Error"] = "Số lượng phải lớn hơn 0!";
                return RedirectToAction(nameof(Index));
            }

            if (cartItem.Product.Stock < quantity)
            {
                TempData["Error"] = $"Chỉ còn {cartItem.Product.Stock} sản phẩm trong kho!";
                return RedirectToAction(nameof(Index));
            }

            cartItem.Quantity = quantity;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã cập nhật số lượng!";
            return RedirectToAction(nameof(Index));
        }

        // Xóa sản phẩm khỏi giỏ hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int cartItemId)
        {
            var userId = _userManager.GetUserId(User);

            var cartItem = await _context.CartItems
                .FirstOrDefaultAsync(c => c.CartItemId == cartItemId && c.UserId == userId);

            if (cartItem == null)
            {
                return NotFound();
            }

            _context.CartItems.Remove(cartItem);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã xóa sản phẩm khỏi giỏ hàng!";
            return RedirectToAction(nameof(Index));
        }

        // Xóa tất cả sản phẩm trong giỏ hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClearCart()
        {
            var userId = _userManager.GetUserId(User);

            var cartItems = await _context.CartItems
                .Where(c => c.UserId == userId)
                .ToListAsync();

            if (cartItems.Any())
            {
                _context.CartItems.RemoveRange(cartItems);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã xóa tất cả sản phẩm khỏi giỏ hàng!";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}