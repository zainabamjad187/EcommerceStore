


using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using EcommerceStore.Data;
using EcommerceStore.Models;
using System.Security.Claims;

namespace EcommerceStore.Controllers
{
    [Authorize(Roles = "Customer")]
    public class AddressController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AddressController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Get logged-in customer ID
        private int? GetUserId()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (int.TryParse(userId, out int id))
                return id;

            return null;
        }

        // VIEW ALL ADDRESSES
        public async Task<IActionResult> Index()
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            var addresses = await _context.Addresses
                .Where(a => a.UserId == userId.Value)
                .OrderByDescending(a => a.AddressId)
                .ToListAsync();

            return View(addresses);
        }

        // ADD ADDRESS PAGE
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // SAVE ADDRESS
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            string fullAddress,
            string city,
            string postalCode,
            string country)
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            if (string.IsNullOrWhiteSpace(fullAddress) ||
                string.IsNullOrWhiteSpace(city) ||
                string.IsNullOrWhiteSpace(postalCode) ||
                string.IsNullOrWhiteSpace(country))
            {
                ViewBag.Error = "Please fill in all fields.";

                ViewBag.FullAddress = fullAddress;
                ViewBag.City = city;
                ViewBag.PostalCode = postalCode;
                ViewBag.Country = country;

                return View();
            }

            Address address = new Address
            {
                UserId = userId.Value,
                FullAddress = fullAddress.Trim(),
                City = city.Trim(),
                PostalCode = postalCode.Trim(),
                Country = country.Trim()
            };

            _context.Addresses.Add(address);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Address added successfully!";

            return RedirectToAction(nameof(Index));
        }

        // EDIT ADDRESS PAGE
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            var address = await _context.Addresses
                .FirstOrDefaultAsync(a =>
                    a.AddressId == id &&
                    a.UserId == userId.Value);

            if (address == null)
                return NotFound();

            return View(address);
        }

        // UPDATE ADDRESS
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int addressId,
            string fullAddress,
            string city,
            string postalCode,
            string country)
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            var address = await _context.Addresses
                .FirstOrDefaultAsync(a =>
                    a.AddressId == addressId &&
                    a.UserId == userId.Value);

            if (address == null)
                return NotFound();

            if (string.IsNullOrWhiteSpace(fullAddress) ||
                string.IsNullOrWhiteSpace(city) ||
                string.IsNullOrWhiteSpace(postalCode) ||
                string.IsNullOrWhiteSpace(country))
            {
                ViewBag.Error = "Please fill in all fields.";

                address.FullAddress = fullAddress ?? "";
                address.City = city ?? "";
                address.PostalCode = postalCode ?? "";
                address.Country = country ?? "";

                return View(address);
            }

            address.FullAddress = fullAddress.Trim();
            address.City = city.Trim();
            address.PostalCode = postalCode.Trim();
            address.Country = country.Trim();

            await _context.SaveChangesAsync();

            TempData["Success"] = "Address updated successfully!";

            return RedirectToAction(nameof(Index));
        }

        // DELETE ADDRESS
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            int? userId = GetUserId();

            if (userId == null)
                return Challenge();

            var address = await _context.Addresses
                .FirstOrDefaultAsync(a =>
                    a.AddressId == id &&
                    a.UserId == userId.Value);

            if (address == null)
                return NotFound();

            bool addressUsedInOrder = await _context.Orders
                .AnyAsync(o =>
                    o.AddressId == id &&
                    o.UserId == userId.Value);

            if (addressUsedInOrder)
            {
                TempData["Error"] =
                    "This address is linked to an order and cannot be deleted.";

                return RedirectToAction(nameof(Index));
            }

            _context.Addresses.Remove(address);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Address deleted successfully!";

            return RedirectToAction(nameof(Index));
        }
    }
}
