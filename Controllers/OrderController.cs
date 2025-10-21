using ASM1.Data;
using ASM1.Models;
using ASM1.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASM1.Controllers
{
    [Authorize]
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public OrderController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Trang checkout
        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            var userId = _userManager.GetUserId(User);

            var cartItems = await _context.CartItems
                .Where(c => c.UserId == userId)
                .Include(c => c.Product)
                .ToListAsync();

            if (!cartItems.Any())
            {
                TempData["Error"] = "Giỏ hàng trống!";
                return RedirectToAction("Index", "Cart");
            }

            // Kiểm tra số lượng tồn kho
            foreach (var item in cartItems)
            {
                if (item.Product.Stock < item.Quantity)
                {
                    TempData["Error"] = $"Sản phẩm '{item.Product.ProductName}' chỉ còn {item.Product.Stock} trong kho!";
                    return RedirectToAction("Index", "Cart");
                }
            }

            var user = await _userManager.GetUserAsync(User);
            var viewModel = new CheckoutViewModel
            {
                ReceiverName = user.FullName ?? user.UserName,
                PhoneNumber = user.PhoneNumber ?? "",
                CartItems = cartItems,
                TotalAmount = cartItems.Sum(c => c.Product.Price * c.Quantity)
            };

            return View(viewModel);
        }

        // Xử lý đặt hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(CheckoutViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var userId = _userManager.GetUserId(User);
                model.CartItems = await _context.CartItems
                    .Where(c => c.UserId == userId)
                    .Include(c => c.Product)
                    .ToListAsync();
                model.TotalAmount = model.CartItems.Sum(c => c.Product.Price * c.Quantity);
                return View("Checkout", model);
            }

            var currentUserId = _userManager.GetUserId(User);

            // Lấy giỏ hàng
            var cartItems = await _context.CartItems
                .Where(c => c.UserId == currentUserId)
                .Include(c => c.Product)
                .ToListAsync();

            if (!cartItems.Any())
            {
                TempData["Error"] = "Giỏ hàng trống!";
                return RedirectToAction("Index", "Cart");
            }

            // Kiểm tra và cập nhật số lượng tồn kho
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                foreach (var item in cartItems)
                {
                    var product = await _context.Products.FindAsync(item.ProductId);
                    if (product.Stock < item.Quantity)
                    {
                        TempData["Error"] = $"Sản phẩm '{product.ProductName}' không đủ số lượng trong kho!";
                        return RedirectToAction("Index", "Cart");
                    }
                    product.Stock -= item.Quantity;
                }

                // Tạo đơn hàng
                var order = new Order
                {
                    UserId = currentUserId,
                    OrderDate = DateTime.Now,
                    TotalAmount = cartItems.Sum(c => c.Product.Price * c.Quantity),
                    Status = "Pending",
                    ShippingAddress = model.ShippingAddress,
                    ReceiverName = model.ReceiverName,
                    PhoneNumber = model.PhoneNumber,
                    Note = model.Note
                };

                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // Tạo chi tiết đơn hàng
                foreach (var item in cartItems)
                {
                    var orderDetail = new OrderDetail
                    {
                        OrderId = order.OrderId,
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        Price = item.Product.Price
                    };
                    _context.OrderDetails.Add(orderDetail);
                }

                // Xóa giỏ hàng
                _context.CartItems.RemoveRange(cartItems);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Đặt hàng thành công!";
                return RedirectToAction("OrderConfirmation", new { id = order.OrderId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Có lỗi xảy ra khi đặt hàng. Vui lòng thử lại!";
                return RedirectToAction("Index", "Cart");
            }
        }

        // Trang xác nhận đơn hàng
        public async Task<IActionResult> OrderConfirmation(int id)
        {
            var userId = _userManager.GetUserId(User);
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userId);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        // Danh sách đơn hàng
        public async Task<IActionResult> MyOrders()
        {
            var userId = _userManager.GetUserId(User);
            var orders = await _context.Orders
                .Where(o => o.UserId == userId)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        // Chi tiết đơn hàng
        public async Task<IActionResult> Details(int id)
        {
            var userId = _userManager.GetUserId(User);
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userId);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        // Hủy đơn hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var userId = _userManager.GetUserId(User);
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status != "Pending")
            {
                TempData["Error"] = "Không thể hủy đơn hàng này!";
                return RedirectToAction(nameof(Details), new { id });
            }

            // Hoàn trả số lượng sản phẩm
            foreach (var detail in order.OrderDetails)
            {
                detail.Product.Stock += detail.Quantity;
            }

            order.Status = "Cancelled";
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã hủy đơn hàng thành công!";
            return RedirectToAction(nameof(MyOrders));
        }
    }
}