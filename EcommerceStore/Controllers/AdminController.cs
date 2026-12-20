

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EcommerceStore.Data;
using EcommerceStore.Models;
using System.Data;

namespace EcommerceStore.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        // =========================
        // ADMIN DASHBOARD
        // =========================

        public async Task<IActionResult> Index()
        {
            ViewBag.TotalProducts =
                await _context.Products.CountAsync();

            ViewBag.TotalUsers =
                await _context.Users.CountAsync(
                    u => u.Role == "Customer");

            ViewBag.TotalOrders =
                await _context.Orders.CountAsync();

            ViewBag.TotalCategories =
                await _context.Categories.CountAsync();

            ViewBag.LowStock =
                await _context.Products.CountAsync(
                    p => p.StockQuantity > 0 &&
                         p.StockQuantity <= 5);

            ViewBag.OutOfStock =
                await _context.Products.CountAsync(
                    p => p.StockQuantity <= 0);

            ViewBag.PendingOrders =
                await _context.Orders.CountAsync(
                    o => o.Status == "Pending");

            ViewBag.TotalSales =
                await _context.Orders
                    .Where(o => o.Status != "Cancelled")
                    .SumAsync(o => (decimal?)o.TotalAmount) ?? 0;

            return View();
        }

        // =========================
        // PRODUCTS
        // =========================

        public async Task<IActionResult> Products()
        {
            var products = await _context.Products
                .Include(p => p.Category)
                .OrderByDescending(p => p.ProductId)
                .ToListAsync();

            return View(products);
        }

        // =========================
        // CATEGORIES
        // =========================

        public async Task<IActionResult> Categories()
        {
            var categories = await _context.Categories
                .OrderBy(c => c.CategoryName)
                .ToListAsync();

            return View(categories);
        }

        // Add Category

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddCategory(
            string categoryName,
            string description)
        {
            if (string.IsNullOrWhiteSpace(categoryName))
            {
                TempData["Message"] =
                    "Category name is required.";

                return RedirectToAction(nameof(Categories));
            }

            categoryName = categoryName.Trim();

            bool exists = await _context.Categories
                .AnyAsync(c =>
                    c.CategoryName.ToLower() ==
                    categoryName.ToLower());

            if (exists)
            {
                TempData["Message"] =
                    "This category already exists.";

                return RedirectToAction(nameof(Categories));
            }

            _context.Categories.Add(new Category
            {
                CategoryName = categoryName,
                Description = description?.Trim() ?? string.Empty
            });

            await _context.SaveChangesAsync();

            TempData["Message"] =
                "Category added successfully.";

            return RedirectToAction(nameof(Categories));
        }

        // Edit Category

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(
            int categoryId,
            string categoryName,
            string description)
        {
            if (categoryId <= 0 ||
                string.IsNullOrWhiteSpace(categoryName))
            {
                TempData["Message"] =
                    "Valid category information is required.";

                return RedirectToAction(nameof(Categories));
            }

            var category = await _context.Categories
                .FindAsync(categoryId);

            if (category == null)
                return NotFound();

            categoryName = categoryName.Trim();

            bool exists = await _context.Categories
                .AnyAsync(c =>
                    c.CategoryId != categoryId &&
                    c.CategoryName.ToLower() ==
                    categoryName.ToLower());

            if (exists)
            {
                TempData["Message"] =
                    "Another category already uses this name.";

                return RedirectToAction(nameof(Categories));
            }

            category.CategoryName = categoryName;

            category.Description =
                description?.Trim() ?? string.Empty;

            await _context.SaveChangesAsync();

            TempData["Message"] =
                "Category updated successfully.";

            return RedirectToAction(nameof(Categories));
        }

        // Delete Category

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(
            int categoryId)
        {
            var category = await _context.Categories
                .FindAsync(categoryId);

            if (category == null)
                return NotFound();

            bool hasProducts = await _context.Products
                .AnyAsync(p => p.CategoryId == categoryId);

            if (hasProducts)
            {
                TempData["Message"] =
                    "Category cannot be deleted because products are linked to it.";

                return RedirectToAction(nameof(Categories));
            }

            _context.Categories.Remove(category);

            await _context.SaveChangesAsync();

            TempData["Message"] =
                "Category deleted successfully.";

            return RedirectToAction(nameof(Categories));
        }

        // =========================
        // ORDERS
        // =========================

        public async Task<IActionResult> Orders()
        {
            var orders = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.Address)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        // Update Order Status

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(
            int id,
            string status)
        {
            var allowedStatuses = new[]
            {
                "Pending",
                "Processing",
                "Shipped",
                "Delivered",
                "Cancelled"
            };

            if (string.IsNullOrWhiteSpace(status) ||
                !allowedStatuses.Contains(status))
            {
                return BadRequest("Invalid order status.");
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                var order = await _context.Orders
                    .Include(o => o.OrderDetails)
                    .ThenInclude(d => d.Product)
                    .FirstOrDefaultAsync(o => o.OrderId == id);

                if (order == null)
                    return NotFound();

                if (order.Status == "Cancelled" &&
                    status != "Cancelled")
                {
                    TempData["Message"] =
                        "Cancelled orders cannot be reopened.";

                    await transaction.RollbackAsync();

                    return RedirectToAction(nameof(Orders));
                }

                if (order.Status == "Delivered" &&
                    status == "Cancelled")
                {
                    TempData["Message"] =
                        "Delivered orders cannot be cancelled.";

                    await transaction.RollbackAsync();

                    return RedirectToAction(nameof(Orders));
                }

                // Restore stock on first cancellation only

                if (status == "Cancelled" &&
                    order.Status != "Cancelled")
                {
                    if (order.OrderDetails == null ||
                        !order.OrderDetails.Any())
                    {
                        TempData["Message"] =
                            "No order details were found.";

                        await transaction.RollbackAsync();

                        return RedirectToAction(nameof(Orders));
                    }

                    foreach (var detail in order.OrderDetails)
                    {
                        if (detail.Product == null)
                        {
                            throw new InvalidOperationException(
                                "A product linked to this order was not found.");
                        }

                        detail.Product.StockQuantity +=
                            detail.Quantity;
                    }
                }

                // Update Order Status

                order.Status = status;

                // Automatically mark COD payment as Paid
                // when order is delivered

                if (status == "Delivered" &&
                    string.Equals(
                        order.PaymentMethod?.Trim(),
                        "Cash on Delivery",
                        StringComparison.OrdinalIgnoreCase))
                {
                    order.PaymentStatus = "Paid";
                }

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                TempData["Message"] =
                    status == "Cancelled"
                    ? "Order cancelled and stock restored successfully."
                    : status == "Delivered"
                        ? "Order delivered and payment status updated successfully."
                        : "Order status updated successfully.";

                return RedirectToAction(nameof(Orders));
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // =========================
        // REVIEW MODERATION
        // =========================

        // View All Reviews

        public async Task<IActionResult> Reviews()
        {
            var reviews = await _context.Reviews
                .Include(r => r.User)
                .Include(r => r.Product)
                .OrderBy(r => r.IsApproved)
                .ThenByDescending(r => r.ReviewDate)
                .ToListAsync();

            ViewBag.PendingReviews =
                await _context.Reviews.CountAsync(
                    r => !r.IsApproved);

            ViewBag.ApprovedReviews =
                await _context.Reviews.CountAsync(
                    r => r.IsApproved);

            return View(reviews);
        }

        // Approve Review

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveReview(int id)
        {
            var review = await _context.Reviews
                .FindAsync(id);

            if (review == null)
                return NotFound();

            if (!review.IsApproved)
            {
                review.IsApproved = true;

                await _context.SaveChangesAsync();
            }

            TempData["Message"] =
                "Review approved successfully.";

            return RedirectToAction(nameof(Reviews));
        }

        // Reject Review

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectReview(int id)
        {
            var review = await _context.Reviews
                .FindAsync(id);

            if (review == null)
                return NotFound();

            _context.Reviews.Remove(review);

            await _context.SaveChangesAsync();

            TempData["Message"] =
                "Review rejected successfully.";

            return RedirectToAction(nameof(Reviews));
        }

        // =========================
        // REPORTS
        // =========================

        public async Task<IActionResult> Reports()
        {
            var orders = await _context.Orders
                .Include(o => o.User)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            // Exclude cancelled orders from revenue

            var validOrders = orders
                .Where(o => o.Status != "Cancelled")
                .ToList();

            ViewBag.TotalOrders = validOrders.Count;

            ViewBag.TotalRevenue = validOrders
                .Sum(o => o.TotalAmount);

            ViewBag.PendingOrders = orders
                .Count(o => o.Status == "Pending");

            ViewBag.ProcessingOrders = orders
                .Count(o => o.Status == "Processing");

            ViewBag.ShippedOrders = orders
                .Count(o => o.Status == "Shipped");

            ViewBag.DeliveredOrders = orders
                .Count(o => o.Status == "Delivered");

            ViewBag.CancelledOrders = orders
                .Count(o => o.Status == "Cancelled");

            // Monthly Sales Report

            ViewBag.MonthlySales = validOrders
                .GroupBy(o => new
                {
                    o.OrderDate.Year,
                    o.OrderDate.Month
                })
                .Select(g => new
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    TotalOrders = g.Count(),
                    Revenue = g.Sum(o => o.TotalAmount)
                })
                .OrderByDescending(g => g.Year)
                .ThenByDescending(g => g.Month)
                .ToList();

            // Recent 10 Orders

            ViewBag.RecentOrders = orders
                .Take(10)
                .ToList();

            return View();
        }

        // =========================
        // CUSTOMERS
        // =========================

        public async Task<IActionResult> Users()
        {
            var users = await _context.Users
                .Where(u => u.Role == "Customer")
                .OrderBy(u => u.FullName)
                .ToListAsync();

            return View(users);
        }
    }
}
