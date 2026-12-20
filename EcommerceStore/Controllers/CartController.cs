

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EcommerceStore.Data;
using EcommerceStore.Models;
using System.Security.Claims;

namespace EcommerceStore.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CartController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Get Logged-in Customer ID
        private int? GetUserId()
        {
            string? userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (int.TryParse(userId, out int id))
            {
                return id;
            }

            return null;
        }

        // Display Cart
        public async Task<IActionResult> Index()
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            var cart = await _context.CartItems
                .Where(c => c.UserId == userId.Value)
                .Include(c => c.Product)
                .ThenInclude(p => p.Category)
                .ToListAsync();

            return View(cart);
        }

        // Add Product to Cart
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToCart(int productId)
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.ProductId == productId);

            if (product == null)
                return NotFound();

            if (product.StockQuantity <= 0)
            {
                TempData["Error"] = "Product is out of stock.";
                return RedirectToAction("Index", "Product");
            }

            var cartItem = await _context.CartItems
                .FirstOrDefaultAsync(c =>
                    c.UserId == userId.Value &&
                    c.ProductId == productId);

            if (cartItem != null)
            {
                if (cartItem.Quantity + 1 > product.StockQuantity)
                {
                    TempData["Error"] =
                        "Not enough stock available.";

                    return RedirectToAction(nameof(Index));
                }

                cartItem.Quantity++;
            }
            else
            {
                var newCartItem = new CartItem
                {
                    UserId = userId.Value,
                    ProductId = productId,
                    Quantity = 1
                };

                _context.CartItems.Add(newCartItem);
            }

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Product added to your cart successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Update Cart Quantity
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(
            int cartItemId,
            int quantity)
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            var item = await _context.CartItems
                .Include(c => c.Product)
                .FirstOrDefaultAsync(c =>
                    c.CartItemId == cartItemId &&
                    c.UserId == userId.Value);

            if (item == null)
                return NotFound();

            // Remove item when quantity is zero or negative
            if (quantity <= 0)
            {
                _context.CartItems.Remove(item);

                await _context.SaveChangesAsync();

                TempData["Success"] =
                    "Product removed from cart.";

                return RedirectToAction(nameof(Index));
            }

            // Check stock availability
            if (quantity > item.Product.StockQuantity)
            {
                TempData["Error"] =
                    "Requested quantity is not available in stock.";

                return RedirectToAction(nameof(Index));
            }

            item.Quantity = quantity;

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Cart quantity updated successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Remove Product from Cart
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int id)
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            var item = await _context.CartItems
                .FirstOrDefaultAsync(c =>
                    c.CartItemId == id &&
                    c.UserId == userId.Value);

            if (item == null)
                return NotFound();

            _context.CartItems.Remove(item);

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Product removed from your cart.";

            return RedirectToAction(nameof(Index));
        }
    }
}
