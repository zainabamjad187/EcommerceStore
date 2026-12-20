
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using EcommerceStore.Data;
using EcommerceStore.Models;
using System.Security.Claims;

namespace EcommerceStore.Controllers
{
    public class ProductController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<ProductController> _logger;

        public ProductController(
            ApplicationDbContext context,
            IWebHostEnvironment environment,
            ILogger<ProductController> logger)
        {
            _context = context;
            _environment = environment;
            _logger = logger;
        }

        // Get Logged-in User ID
        private int? GetLoggedInUserId()
        {
            string? userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (int.TryParse(userId, out int id))
                return id;

            return null;
        }

        // Search, Filter and Sort Products
        [HttpGet]
        public async Task<IActionResult> Index(
            string? search,
            int? categoryId,
            decimal? minPrice,
            decimal? maxPrice,
            string? sortBy)
        {
            var allPrices = await _context.Products
                .Select(p => p.Price)
                .ToListAsync();

            decimal lowestPrice =
                allPrices.Any() ? allPrices.Min() : 0;

            decimal highestPrice =
                allPrices.Any() ? allPrices.Max() : 0;

            decimal selectedMin = minPrice ?? lowestPrice;
            decimal selectedMax = maxPrice ?? highestPrice;

            var products = _context.Products
                .Include(p => p.Category)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                products = products.Where(p =>
                    p.ProductName.Contains(search) ||
                    p.Description.Contains(search));
            }

            if (categoryId.HasValue)
            {
                products = products.Where(p =>
                    p.CategoryId == categoryId.Value);
            }

            if (selectedMin <= selectedMax)
            {
                products = products.Where(p =>
                    p.Price >= selectedMin &&
                    p.Price <= selectedMax);
            }
            else
            {
                products = products.Where(p => false);
            }

            switch (sortBy)
            {
                case "low":
                    products = products.OrderBy(p => p.Price);
                    break;

                case "high":
                    products = products.OrderByDescending(p => p.Price);
                    break;

                case "newest":
                    products = products.OrderByDescending(
                        p => p.ProductId);
                    break;

                case "oldest":
                    products = products.OrderBy(
                        p => p.ProductId);
                    break;

                default:
                    products = products.OrderByDescending(
                        p => p.ProductId);
                    break;
            }

            ViewBag.Categories = new SelectList(
                await _context.Categories.ToListAsync(),
                "CategoryId",
                "CategoryName",
                categoryId);

            ViewBag.MinimumPrice = lowestPrice;
            ViewBag.MaximumPrice = highestPrice;
            ViewBag.SelectedMinPrice = selectedMin;
            ViewBag.SelectedMaxPrice = selectedMax;
            ViewBag.Search = search;
            ViewBag.CategoryId = categoryId;
            ViewBag.SortBy = sortBy;

            return View(await products.ToListAsync());
        }

        // Product Details with Approved Reviews
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.ProductId == id);

            if (product == null)
                return NotFound();

            int? userId = GetLoggedInUserId();

            var approvedReviews = await _context.Reviews
                .Include(r => r.User)
                .Where(r =>
                    r.ProductId == id &&
                    r.IsApproved)
                .OrderByDescending(r => r.ReviewDate)
                .ToListAsync();

            ViewBag.ReviewCount = approvedReviews.Count;

            ViewBag.AverageRating = approvedReviews.Count > 0
                ? approvedReviews.Average(r => r.Rating)
                : 0;

            ViewBag.Reviews = approvedReviews
                .Where(r => !userId.HasValue ||
                            r.UserId != userId.Value)
                .ToList();

            Review? myReview = null;

            if (userId.HasValue)
            {
                myReview = await _context.Reviews
                    .FirstOrDefaultAsync(r =>
                        r.ProductId == id &&
                        r.UserId == userId.Value);
            }

            ViewBag.MyReview = myReview;

            return View(product);
        }

        // Submit Product Review
        [Authorize(Roles = "Customer")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddReview(
            int productId,
            int rating,
            string? comment)
        {
            int? userId = GetLoggedInUserId();

            if (!userId.HasValue)
                return Challenge();

            try
            {
                var product = await _context.Products
                    .FindAsync(productId);

                if (product == null)
                    return NotFound();

                if (rating < 1 || rating > 5)
                {
                    TempData["Error"] =
                        "Rating must be between 1 and 5.";

                    return RedirectToAction(
                        nameof(Details), new { id = productId });
                }

                if (string.IsNullOrWhiteSpace(comment))
                {
                    TempData["Error"] =
                        "Please write a review.";

                    return RedirectToAction(
                        nameof(Details), new { id = productId });
                }

                comment = comment.Trim();

                if (comment.Length > 1000)
                {
                    TempData["Error"] =
                        "Review cannot exceed 1000 characters.";

                    return RedirectToAction(
                        nameof(Details), new { id = productId });
                }

                // Verify delivered purchase
                bool hasPurchased = await _context.OrderDetails
                    .AnyAsync(od =>
                        od.ProductId == productId &&
                        od.Order.UserId == userId.Value &&
                        od.Order.Status == "Delivered");

                if (!hasPurchased)
                {
                    TempData["Error"] =
                        "You can review only products from delivered orders.";

                    return RedirectToAction(
                        nameof(Details), new { id = productId });
                }

                // Prevent duplicate reviews
                bool alreadyReviewed = await _context.Reviews
                    .AnyAsync(r =>
                        r.UserId == userId.Value &&
                        r.ProductId == productId);

                if (alreadyReviewed)
                {
                    TempData["Error"] =
                        "You have already reviewed this product.";

                    return RedirectToAction(
                        nameof(Details), new { id = productId });
                }

                var review = new Review
                {
                    UserId = userId.Value,
                    ProductId = productId,
                    Rating = rating,
                    Comment = comment,
                    ReviewDate = DateTime.Now,
                    IsApproved = false
                };

                _context.Reviews.Add(review);

                await _context.SaveChangesAsync();

                TempData["Success"] =
                    "Your review has been submitted and is awaiting admin approval.";

            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error saving review for ProductId {ProductId} and UserId {UserId}",
                    productId,
                    userId.Value);

                TempData["Error"] =
                    "Your review could not be saved. Please check the application error log.";
            }

            return RedirectToAction(
                nameof(Details), new { id = productId });
        }

        // Edit Customer's Own Review
        [Authorize(Roles = "Customer")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditReview(
            int reviewId,
            int productId,
            int rating,
            string? comment)
        {
            int? userId = GetLoggedInUserId();

            if (!userId.HasValue)
                return Challenge();

            try
            {
                var review = await _context.Reviews
                    .FirstOrDefaultAsync(r =>
                        r.ReviewId == reviewId &&
                        r.ProductId == productId &&
                        r.UserId == userId.Value);

                if (review == null)
                    return NotFound();

                if (rating < 1 || rating > 5)
                {
                    TempData["Error"] =
                        "Rating must be between 1 and 5.";

                    return RedirectToAction(
                        nameof(Details), new { id = productId });
                }

                if (string.IsNullOrWhiteSpace(comment))
                {
                    TempData["Error"] =
                        "Please write a review.";

                    return RedirectToAction(
                        nameof(Details), new { id = productId });
                }

                comment = comment.Trim();

                if (comment.Length > 1000)
                {
                    TempData["Error"] =
                        "Review cannot exceed 1000 characters.";

                    return RedirectToAction(
                        nameof(Details), new { id = productId });
                }

                review.Rating = rating;
                review.Comment = comment;
                review.ReviewDate = DateTime.Now;

                // Edited review requires approval again
                review.IsApproved = false;

                await _context.SaveChangesAsync();

                TempData["Success"] =
                    "Your review has been updated and is awaiting admin approval.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error updating review {ReviewId}",
                    reviewId);

                TempData["Error"] =
                    "Your review could not be updated. Please check the application error log.";
            }

            return RedirectToAction(
                nameof(Details), new { id = productId });
        }

        // Upload Product Image
        private async Task<string?> UploadImage(
            IFormFile? imageFile)
        {
            if (imageFile == null || imageFile.Length == 0)
                return null;

            string[] allowedExtensions =
            {
                ".jpg",
                ".jpeg",
                ".png",
                ".webp"
            };

            string extension = Path
                .GetExtension(imageFile.FileName)
                .ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
            {
                throw new InvalidOperationException(
                    "Only JPG, JPEG, PNG and WEBP images are allowed.");
            }

            if (imageFile.Length > 5 * 1024 * 1024)
            {
                throw new InvalidOperationException(
                    "Image size cannot exceed 5 MB.");
            }

            string folder = Path.Combine(
                _environment.WebRootPath,
                "images",
                "products");

            Directory.CreateDirectory(folder);

            string fileName =
                Guid.NewGuid().ToString() + extension;

            string filePath = Path.Combine(
                folder,
                fileName);

            using (var stream = new FileStream(
                filePath,
                FileMode.Create))
            {
                await imageFile.CopyToAsync(stream);
            }

            return "/images/products/" + fileName;
        }

        // Delete Uploaded Image
        private void DeleteImage(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return;

            if (!imageUrl.StartsWith(
                "/images/products/",
                StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string fileName = Path.GetFileName(imageUrl);

            string filePath = Path.Combine(
                _environment.WebRootPath,
                "images",
                "products",
                fileName);

            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }
        }

        // Create Product - GET
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await LoadCategories();

            return View();
        }

        // Create Product - POST
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            Product product,
            IFormFile? imageFile)
        {
            if (product.Price <= 0)
            {
                ModelState.AddModelError(
                    "Price",
                    "Price must be greater than zero.");
            }

            if (product.StockQuantity < 0)
            {
                ModelState.AddModelError(
                    "StockQuantity",
                    "Stock cannot be negative.");
            }

            bool categoryExists = await _context.Categories
                .AnyAsync(c =>
                    c.CategoryId == product.CategoryId);

            if (!categoryExists)
            {
                ModelState.AddModelError(
                    "CategoryId",
                    "Please select a valid category.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    product.ProductId = 0;

                    product.ImageUrl =
                        await UploadImage(imageFile)
                        ?? string.Empty;

                    _context.Products.Add(product);

                    await _context.SaveChangesAsync();

                    TempData["Success"] =
                        "Product added successfully!";

                    return RedirectToAction(
                        "Index", "Admin");
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(
                        "imageFile", ex.Message);
                }
            }

            await LoadCategories(product.CategoryId);

            return View(product);
        }

        // Edit Product - GET
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _context.Products
                .FindAsync(id);

            if (product == null)
                return NotFound();

            await LoadCategories(product.CategoryId);

            return View(product);
        }

        // Edit Product - POST
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            Product product,
            IFormFile? imageFile)
        {
            if (id != product.ProductId)
                return NotFound();

            var existingProduct = await _context.Products
                .FindAsync(id);

            if (existingProduct == null)
                return NotFound();

            if (product.Price <= 0)
            {
                ModelState.AddModelError(
                    "Price",
                    "Price must be greater than zero.");
            }

            if (product.StockQuantity < 0)
            {
                ModelState.AddModelError(
                    "StockQuantity",
                    "Stock cannot be negative.");
            }

            bool categoryExists = await _context.Categories
                .AnyAsync(c =>
                    c.CategoryId == product.CategoryId);

            if (!categoryExists)
            {
                ModelState.AddModelError(
                    "CategoryId",
                    "Please select a valid category.");
            }

            if (ModelState.IsValid)
            {
                string? oldImage = existingProduct.ImageUrl;

                try
                {
                    existingProduct.ProductName =
                        product.ProductName;

                    existingProduct.Description =
                        product.Description;

                    existingProduct.Price =
                        product.Price;

                    existingProduct.Material =
                        product.Material;

                    existingProduct.Purity =
                        product.Purity;

                    existingProduct.Weight =
                        product.Weight;

                    existingProduct.Size =
                        product.Size;

                    existingProduct.StockQuantity =
                        product.StockQuantity;

                    existingProduct.CategoryId =
                        product.CategoryId;

                    string? newImage =
                        await UploadImage(imageFile);

                    if (newImage != null)
                    {
                        existingProduct.ImageUrl = newImage;
                    }

                    await _context.SaveChangesAsync();

                    if (newImage != null)
                    {
                        DeleteImage(oldImage);
                    }

                    TempData["Success"] =
                        "Product updated successfully!";

                    return RedirectToAction(
                        "Index", "Admin");
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(
                        "imageFile", ex.Message);
                }
            }

            await LoadCategories(product.CategoryId);

            return View(product);
        }

        // Delete Product - GET
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(
                    p => p.ProductId == id);

            if (product == null)
                return NotFound();

            return View(product);
        }

        // Delete Product - POST
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(
            int id)
        {
            var product = await _context.Products
                .FindAsync(id);

            if (product == null)
                return NotFound();

            bool hasOrderDetails = await _context.OrderDetails
                .AnyAsync(od => od.ProductId == id);

            if (hasOrderDetails)
            {
                TempData["Error"] =
                    "This product cannot be deleted because it exists in order history.";

                return RedirectToAction(
                    "Products", "Admin");
            }

            bool existsInCart = await _context.CartItems
                .AnyAsync(c => c.ProductId == id);

            bool existsInWishlist = await _context.Wishlists
                .AnyAsync(w => w.ProductId == id);

            if (existsInCart || existsInWishlist)
            {
                TempData["Error"] =
                    "This product is currently in a customer cart or wishlist. Remove those entries before deleting it.";

                return RedirectToAction(
                    "Products", "Admin");
            }

            string? imageUrl = product.ImageUrl;

            _context.Products.Remove(product);

            await _context.SaveChangesAsync();

            DeleteImage(imageUrl);

            TempData["Success"] =
                "Product deleted successfully!";

            return RedirectToAction(
                "Products", "Admin");
        }

        // Load Categories
        private async Task LoadCategories(
            int? selectedCategory = null)
        {
            ViewBag.Categories = new SelectList(
                await _context.Categories.ToListAsync(),
                "CategoryId",
                "CategoryName",
                selectedCategory);
        }
    }
}

