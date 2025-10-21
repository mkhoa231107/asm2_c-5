using ASM1.Data;
using ASM1.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASM1.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AdminController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Dashboard
        public async Task<IActionResult> Index()
        {
            var totalProducts = await _context.Products.CountAsync();
            var totalUsers = await _userManager.Users.CountAsync();
            var totalOrders = await _context.Orders.CountAsync();
            var pendingOrders = await _context.Orders.CountAsync(o => o.Status == "Pending");

            ViewBag.TotalProducts = totalProducts;
            ViewBag.TotalUsers = totalUsers;
            ViewBag.TotalOrders = totalOrders;
            ViewBag.PendingOrders = pendingOrders;

            return View();
        }

        // ========== QUẢN LÝ PRODUCTS ==========

        // Danh sách Products
        public async Task<IActionResult> Products()
        {
            var products = await _context.Products.Include(p => p.Category).ToListAsync();
            return View(products);
        }

        // Thêm Product - GET
        public async Task<IActionResult> CreateProduct()
        {
            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View();
        }

        // Thêm Product - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateProduct(Product product)
        {
            ModelState.Remove("Category");

            if (ModelState.IsValid)
            {
                _context.Products.Add(product);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm sản phẩm thành công!";
                return RedirectToAction(nameof(Products));
            }

            foreach (var modelState in ModelState.Values)
            {
                foreach (var error in modelState.Errors)
                {
                    Console.WriteLine($"Validation Error: {error.ErrorMessage}");
                }
            }

            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(product);
        }

        // Sửa Product - GET
        public async Task<IActionResult> EditProduct(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(product);
        }

        // Sửa Product - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProduct(int id, Product product)
        {
            if (id != product.ProductId)
            {
                return NotFound();
            }

            ModelState.Remove("Category");

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(product);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Cập nhật sản phẩm thành công!";
                    return RedirectToAction(nameof(Products));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ProductExists(product.ProductId))
                    {
                        return NotFound();
                    }
                    throw;
                }
            }

            foreach (var modelState in ModelState.Values)
            {
                foreach (var error in modelState.Errors)
                {
                    Console.WriteLine($"Validation Error: {error.ErrorMessage}");
                }
            }

            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(product);
        }

        // Xóa Product - GET
        public async Task<IActionResult> DeleteProduct(int? id)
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

        // Xóa Product - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProduct(int ProductId)
        {
            var product = await _context.Products.FindAsync(ProductId);
            if (product != null)
            {
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Xóa sản phẩm thành công!";
            }
            return RedirectToAction(nameof(Products));
        }

        // ========== QUẢN LÝ ORDERS ==========

        // Danh sách Orders
        public async Task<IActionResult> Orders(string status = "All")
        {
            var ordersQuery = _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .AsQueryable();

            if (status != "All")
            {
                ordersQuery = ordersQuery.Where(o => o.Status == status);
            }

            var orders = await ordersQuery
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            ViewBag.CurrentStatus = status;
            ViewBag.TotalOrders = orders.Count;
            ViewBag.TotalAmount = orders.Sum(o => o.TotalAmount);

            return View(orders);
        }

        // Chi tiết Order
        public async Task<IActionResult> OrderDetails(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var order = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        // Thêm Order - GET
        public async Task<IActionResult> CreateOrder()
        {
            ViewBag.Users = await _userManager.Users.ToListAsync();
            ViewBag.Products = await _context.Products.Where(p => p.Stock > 0).ToListAsync();
            return View();
        }

        // Thêm Order - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateOrder(CreateOrderViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Users = await _userManager.Users.ToListAsync();
                ViewBag.Products = await _context.Products.Where(p => p.Stock > 0).ToListAsync();
                return View(model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Kiểm tra số lượng tồn kho
                foreach (var item in model.OrderItems)
                {
                    var product = await _context.Products.FindAsync(item.ProductId);
                    if (product == null || product.Stock < item.Quantity)
                    {
                        TempData["Error"] = $"Sản phẩm không đủ số lượng trong kho!";
                        ViewBag.Users = await _userManager.Users.ToListAsync();
                        ViewBag.Products = await _context.Products.Where(p => p.Stock > 0).ToListAsync();
                        return View(model);
                    }
                }

                // Tạo đơn hàng
                var order = new Order
                {
                    UserId = model.UserId,
                    OrderDate = DateTime.Now,
                    Status = model.Status,
                    ShippingAddress = model.ShippingAddress,
                    ReceiverName = model.ReceiverName,
                    PhoneNumber = model.PhoneNumber,
                    Note = model.Note ?? "",
                    TotalAmount = 0
                };

                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // Tạo chi tiết đơn hàng và tính tổng tiền
                decimal totalAmount = 0;
                foreach (var item in model.OrderItems)
                {
                    var product = await _context.Products.FindAsync(item.ProductId);

                    var orderDetail = new OrderDetail
                    {
                        OrderId = order.OrderId,
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        Price = product.Price
                    };
                    _context.OrderDetails.Add(orderDetail);

                    totalAmount += product.Price * item.Quantity;
                    product.Stock -= item.Quantity;
                }

                order.TotalAmount = totalAmount;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Thêm đơn hàng thành công!";
                return RedirectToAction(nameof(Orders));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = $"Có lỗi xảy ra: {ex.Message}";
                ViewBag.Users = await _userManager.Users.ToListAsync();
                ViewBag.Products = await _context.Products.Where(p => p.Stock > 0).ToListAsync();
                return View(model);
            }
        }

        // Sửa Order - GET
        public async Task<IActionResult> EditOrder(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null)
            {
                return NotFound();
            }

            var model = new EditOrderViewModel
            {
                OrderId = order.OrderId,
                Status = order.Status,
                ShippingAddress = order.ShippingAddress,
                ReceiverName = order.ReceiverName,
                PhoneNumber = order.PhoneNumber,
                Note = order.Note
            };

            return View(model);
        }

        // Sửa Order - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditOrder(int id, EditOrderViewModel model)
        {
            if (id != model.OrderId)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var order = await _context.Orders.FindAsync(id);
            if (order == null)
            {
                return NotFound();
            }

            // Nếu thay đổi trạng thái từ Cancelled sang trạng thái khác, cần kiểm tra tồn kho
            if (order.Status == "Cancelled" && model.Status != "Cancelled")
            {
                var orderDetails = await _context.OrderDetails
                    .Include(od => od.Product)
                    .Where(od => od.OrderId == id)
                    .ToListAsync();

                foreach (var detail in orderDetails)
                {
                    if (detail.Product.Stock < detail.Quantity)
                    {
                        TempData["Error"] = $"Không đủ số lượng tồn kho cho sản phẩm '{detail.Product.ProductName}'!";
                        return View(model);
                    }
                    detail.Product.Stock -= detail.Quantity;
                }
            }
            // Nếu thay đổi từ trạng thái khác sang Cancelled, hoàn trả tồn kho
            else if (order.Status != "Cancelled" && model.Status == "Cancelled")
            {
                var orderDetails = await _context.OrderDetails
                    .Include(od => od.Product)
                    .Where(od => od.OrderId == id)
                    .ToListAsync();

                foreach (var detail in orderDetails)
                {
                    detail.Product.Stock += detail.Quantity;
                }
            }

            order.Status = model.Status;
            order.ShippingAddress = model.ShippingAddress;
            order.ReceiverName = model.ReceiverName;
            order.PhoneNumber = model.PhoneNumber;
            order.Note = model.Note ?? "";

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật đơn hàng thành công!";
            return RedirectToAction(nameof(Orders));
        }

        // Xóa Order - GET
        public async Task<IActionResult> DeleteOrder(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var order = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.OrderId == id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        // Xóa Order - POST
        [HttpPost]
        [ActionName("DeleteOrder")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteOrderConfirmed(int OrderId)
        {
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.OrderId == OrderId);

            if (order != null)
            {
                // Hoàn trả số lượng tồn kho nếu đơn hàng chưa bị hủy
                if (order.Status != "Cancelled")
                {
                    foreach (var detail in order.OrderDetails)
                    {
                        detail.Product.Stock += detail.Quantity;
                    }
                }

                _context.Orders.Remove(order);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Xóa đơn hàng thành công!";
            }

            return RedirectToAction(nameof(Orders));
        }

        // ========== QUẢN LÝ USERS (GUESTS) ==========

        // Danh sách Users
        public async Task<IActionResult> Users()
        {
            var users = await _userManager.Users.ToListAsync();
            var userWithRoles = new List<UserWithRoleViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                userWithRoles.Add(new UserWithRoleViewModel
                {
                    User = user,
                    Roles = roles.ToList()
                });
            }

            return View(userWithRoles);
        }

        // Sửa User - GET
        public async Task<IActionResult> EditUser(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new EditUserViewModel
            {
                Id = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                CurrentRole = roles.FirstOrDefault() ?? "Guest"
            };

            return View(model);
        }

        // Sửa User - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditUser(EditUserViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = await _userManager.FindByIdAsync(model.Id);
                if (user == null)
                {
                    return NotFound();
                }

                user.Email = model.Email;
                user.PhoneNumber = model.PhoneNumber;

                var result = await _userManager.UpdateAsync(user);
                if (result.Succeeded)
                {
                    var currentRoles = await _userManager.GetRolesAsync(user);
                    if (!currentRoles.Contains(model.CurrentRole))
                    {
                        await _userManager.RemoveFromRolesAsync(user, currentRoles);
                        await _userManager.AddToRoleAsync(user, model.CurrentRole);
                    }

                    TempData["Success"] = "Cập nhật người dùng thành công!";
                    return RedirectToAction(nameof(Users));
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }
            }
            return View(model);
        }

        // Xóa User - GET
        public async Task<IActionResult> DeleteUser(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new UserWithRoleViewModel
            {
                User = user,
                Roles = roles.ToList()
            };

            return View(model);
        }

        [HttpPost]
        [ActionName("DeleteUser")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUserConfirmed(string Id)
        {
            var user = await _userManager.FindByIdAsync(Id);
            if (user != null)
            {
                var currentUser = await _userManager.GetUserAsync(User);
                if (currentUser.Id == user.Id)
                {
                    TempData["Error"] = "Bạn không thể xóa tài khoản của chính mình!";
                    return RedirectToAction(nameof(Users));
                }

                var result = await _userManager.DeleteAsync(user);
                if (result.Succeeded)
                {
                    TempData["Success"] = "Xóa người dùng thành công!";
                }
                else
                {
                    TempData["Error"] = "Có lỗi xảy ra khi xóa người dùng!";
                }
            }
            return RedirectToAction(nameof(Users));
        }

        // Helper methods
        private bool ProductExists(int id)
        {
            return _context.Products.Any(e => e.ProductId == id);
        }
    }

    // ViewModels
    public class UserWithRoleViewModel
    {
        public ApplicationUser User { get; set; }
        public List<string> Roles { get; set; }
    }

    public class EditUserViewModel
    {
        public string Id { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public string CurrentRole { get; set; }
    }

    public class CreateOrderViewModel
    {
        public string UserId { get; set; }
        public string ReceiverName { get; set; }
        public string PhoneNumber { get; set; }
        public string ShippingAddress { get; set; }
        public string? Note { get; set; }
        public string Status { get; set; } = "Pending";
        public List<OrderItemViewModel> OrderItems { get; set; } = new List<OrderItemViewModel>();
    }

    public class OrderItemViewModel
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }

    public class EditOrderViewModel
    {
        public int OrderId { get; set; }
        public string Status { get; set; }
        public string ReceiverName { get; set; }
        public string PhoneNumber { get; set; }
        public string ShippingAddress { get; set; }
        public string? Note { get; set; }
    }
}