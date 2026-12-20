

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EcommerceStore.Data;
using System.Security.Claims;

namespace EcommerceStore.Controllers
{
    [Authorize(Roles = "Customer")]
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;

        public OrderController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Get Logged-in Customer ID
        private int? GetLoggedInUserId()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (int.TryParse(userId, out int id))
                return id;

            return null;
        }

        // Customer Order History
        public async Task<IActionResult> Index()
        {
            int? userId = GetLoggedInUserId();

            if (userId == null)
                return Challenge();

            var orders = await _context.Orders
                .Include(o => o.Address)
                .Where(o => o.UserId == userId.Value)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        // Individual Order Details
        public async Task<IActionResult> Details(int id)
        {
            int? userId = GetLoggedInUserId();

            if (userId == null)
                return Challenge();

            var order = await _context.Orders
                .Include(o => o.Address)
                .Include(o => o.User)
                .FirstOrDefaultAsync(o =>
                    o.OrderId == id &&
                    o.UserId == userId.Value);

            if (order == null)
                return NotFound();

            var details = await _context.OrderDetails
                .Include(d => d.Product)
                .Where(d => d.OrderId == id)
                .ToListAsync();

            ViewBag.OrderDetails = details;

            return View(order);
        }
    }
}
