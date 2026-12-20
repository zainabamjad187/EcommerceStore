
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EcommerceStore.Data;
using EcommerceStore.Models;
using System.Security.Claims;
using System.Data;

namespace EcommerceStore.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CheckoutController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CheckoutController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Get Logged-in Customer ID
        private int? GetUserId()
        {
            string? userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (int.TryParse(userId, out int id))
                return id;

            return null;
        }

        // Checkout Page
        [HttpGet]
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

            if (!cart.Any())
            {
                TempData["Error"] = "Your cart is empty.";
                return RedirectToAction("Index", "Cart");
            }

            if (cart.Any(c =>
                c.Product == null ||
                c.Quantity <= 0 ||
                c.Product.StockQuantity < c.Quantity))
            {
                TempData["Error"] =
                    "One or more cart products are unavailable. Please update your cart.";

                return RedirectToAction("Index", "Cart");
            }

            // Load customer's saved addresses
            ViewBag.Addresses = await _context.Addresses
                .Where(a => a.UserId == userId.Value)
                .OrderByDescending(a => a.AddressId)
                .ToListAsync();

            return View(cart);
        }

        // Place Order - Cash on Delivery
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(
            int? addressId,
            string? fullAddress,
            string? city,
            string? postalCode,
            string? country)
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            // Validate new address only when no saved address is selected
            if (addressId == null)
            {
                fullAddress = fullAddress?.Trim() ?? "";
                city = city?.Trim() ?? "";
                postalCode = postalCode?.Trim() ?? "";
                country = country?.Trim() ?? "";

                if (string.IsNullOrWhiteSpace(fullAddress) ||
                    string.IsNullOrWhiteSpace(city) ||
                    string.IsNullOrWhiteSpace(country))
                {
                    TempData["Error"] =
                        "Please enter your complete delivery address.";

                    return RedirectToAction(nameof(Index));
                }
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                // Get customer's cart
                var cart = await _context.CartItems
                    .Where(c => c.UserId == userId.Value)
                    .Include(c => c.Product)
                    .ToListAsync();

                if (!cart.Any())
                {
                    await transaction.RollbackAsync();

                    TempData["Error"] = "Your cart is empty.";

                    return RedirectToAction("Index", "Cart");
                }

                // Validate products and stock
                foreach (var item in cart)
                {
                    if (item.Product == null || item.Quantity <= 0)
                    {
                        throw new InvalidOperationException(
                            "Invalid cart item found.");
                    }

                    if (item.Product.StockQuantity < item.Quantity)
                    {
                        throw new InvalidOperationException(
                            $"Insufficient stock for {item.Product.ProductName}.");
                    }
                }

                Address address;

                // Use existing saved address
                if (addressId.HasValue)
                {
                    address = await _context.Addresses
                        .FirstOrDefaultAsync(a =>
                            a.AddressId == addressId.Value &&
                            a.UserId == userId.Value)
                        ?? throw new InvalidOperationException(
                            "Selected delivery address was not found.");
                }
                else
                {
                    // Create new delivery address
                    address = new Address
                    {
                        UserId = userId.Value,
                        FullAddress = fullAddress!,
                        City = city!,
                        PostalCode = postalCode ?? "",
                        Country = country!
                    };

                    _context.Addresses.Add(address);

                    await _context.SaveChangesAsync();
                }

                // Calculate total
                decimal total = cart.Sum(item =>
                    item.Product.Price * item.Quantity);

                // Generate unique order number
                string orderNumber =
                    "ORD-" +
                    Guid.NewGuid().ToString("N")[..20].ToUpper();

                // Create order
                var order = new Order
                {
                    UserId = userId.Value,
                    AddressId = address.AddressId,
                    OrderNumber = orderNumber,
                    OrderDate = DateTime.Now,
                    TotalAmount = total,
                    Status = "Pending",
                    PaymentMethod = "Cash on Delivery",
                    PaymentStatus = "Pending"
                };

                _context.Orders.Add(order);

                await _context.SaveChangesAsync();

                // Deduct stock and create order details
                foreach (var item in cart)
                {
                    int updatedRows = await _context.Products
                        .Where(p =>
                            p.ProductId == item.ProductId &&
                            p.StockQuantity >= item.Quantity)
                        .ExecuteUpdateAsync(update => update
                            .SetProperty(
                                p => p.StockQuantity,
                                p => p.StockQuantity - item.Quantity));

                    if (updatedRows == 0)
                    {
                        throw new InvalidOperationException(
                            $"Insufficient stock for {item.Product.ProductName}.");
                    }

                    var orderDetail = new OrderDetail
                    {
                        OrderId = order.OrderId,
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        Price = item.Product.Price
                    };

                    _context.OrderDetails.Add(orderDetail);
                }

                // Remove purchased products from cart
                _context.CartItems.RemoveRange(cart);

                await _context.SaveChangesAsync();

                // Commit transaction
                await transaction.CommitAsync();

                TempData["Success"] =
                    "Your order has been placed successfully!";

                TempData["OrderNumber"] = order.OrderNumber;

                return RedirectToAction("Index", "Order");
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync();

                TempData["Error"] = ex.Message;

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
    }
}




