

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EcommerceStore.Data;
using EcommerceStore.Models;
using System.Security.Claims;

namespace EcommerceStore.Controllers
{
    [Authorize(Roles = "Customer")]
    public class WishlistController : Controller
    {
        private readonly ApplicationDbContext _context;

        public WishlistController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Get logged-in customer ID
        private int? GetUserId()
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (int.TryParse(userId, out int id))
            {
                return id;
            }

            return null;
        }

        // View Wishlist
        public async Task<IActionResult> Index()
        {
            int? userId = GetUserId();

            if (!userId.HasValue)
            {
                return Challenge();
            }

            var wishlist = await _context.Wishlists
                .Where(w => w.UserId == userId.Value)
                .Include(w => w.Product)
                .ThenInclude(p => p.Category)
                .OrderByDescending(w => w.WishlistId)
                .ToListAsync();

            return View(wishlist);
        }

        // Add Product to Wishlist
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToWishlist(int productId)
        {
            int? userId = GetUserId();

            if (!userId.HasValue)
            {
                return Challenge();
            }

            var product = await _context.Products
                .FindAsync(productId);

            if (product == null)
            {
                return NotFound();
            }

            bool alreadyExists = await _context.Wishlists
                .AnyAsync(w =>
                    w.UserId == userId.Value &&
                    w.ProductId == productId);

            if (!alreadyExists)
            {
                var wishlistItem = new Wishlist
                {
                    UserId = userId.Value,
                    ProductId = productId
                };

                _context.Wishlists.Add(wishlistItem);

                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        // Remove Product from Wishlist
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int id)
        {
            int? userId = GetUserId();

            if (!userId.HasValue)
            {
                return Challenge();
            }

            var item = await _context.Wishlists
                .FirstOrDefaultAsync(w =>
                    w.WishlistId == id &&
                    w.UserId == userId.Value);

            if (item == null)
            {
                return NotFound();
            }

            _context.Wishlists.Remove(item);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}
