using System.ComponentModel.DataAnnotations;
using EcommerceStore.Models;

namespace EcommerceStore.Tests;

public class UnitTest1
{
    [Fact]
    public void Product_WithValidName_ShouldPassValidation()
    {
        // Arrange
        var product = new Product
        {
            ProductName = "Gold Ring",
            Price = 5000,
            StockQuantity = 10
        };

        var context = new ValidationContext(product);
        var results = new List<ValidationResult>();

        // Act
        bool isValid = Validator.TryValidateObject(
            product, context, results, validateAllProperties: true);

        // Assert
        Assert.True(isValid);
    }

    [Fact]
    public void Product_WithoutName_ShouldFailValidation()
    {
        // Arrange
        var product = new Product
        {
            ProductName = ""
        };

        var context = new ValidationContext(product);
        var results = new List<ValidationResult>();

        // Act
        bool isValid = Validator.TryValidateObject(
            product, context, results, validateAllProperties: true);

        // Assert
        Assert.False(isValid);
    }
}
