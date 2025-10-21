using ASM1.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ASM1.Controllers
{
    public class SetupController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;

        public SetupController(RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager)
        {
            _roleManager = roleManager;
            _userManager = userManager;
        }

        // Truy cập: /Setup/CreateRoles
        public async Task<IActionResult> CreateRoles()
        {
            var messages = new List<string>();

            // Tạo Admin role
            if (!await _roleManager.RoleExistsAsync("Admin"))
            {
                var result = await _roleManager.CreateAsync(new IdentityRole("Admin"));
                messages.Add(result.Succeeded ? "✓ Tạo role Admin thành công" : "✗ Lỗi tạo role Admin");
            }
            else
            {
                messages.Add("✓ Role Admin đã tồn tại");
            }

            // Tạo Guest role
            if (!await _roleManager.RoleExistsAsync("Guest"))
            {
                var result = await _roleManager.CreateAsync(new IdentityRole("Guest"));
                messages.Add(result.Succeeded ? "✓ Tạo role Guest thành công" : "✗ Lỗi tạo role Guest");
            }
            else
            {
                messages.Add("✓ Role Guest đã tồn tại");
            }

            // Tạo Admin user
            var adminEmail = "admin@admin.com";
            var adminUser = await _userManager.FindByEmailAsync(adminEmail);

            if (adminUser == null)
            {
                var newAdmin = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    EmailConfirmed = true
                };

                var result = await _userManager.CreateAsync(newAdmin, "Admin@123");

                if (result.Succeeded)
                {
                    await _userManager.AddToRoleAsync(newAdmin, "Admin");
                    messages.Add("✓ Tạo tài khoản Admin thành công (admin@admin.com / Admin@123)");
                }
                else
                {
                    messages.Add("✗ Lỗi tạo tài khoản Admin: " + string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
            else
            {
                messages.Add("✓ Tài khoản Admin đã tồn tại");
            }

            ViewBag.Messages = messages;
            return View();
        }

        // Xem danh sách roles
        public IActionResult ListRoles()
        {
            var roles = _roleManager.Roles.ToList();
            return View(roles);
        }
    }
}