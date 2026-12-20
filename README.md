# Luxe Jewellery – E-Commerce Website

## Project Overview
Luxe Jewellery is an ASP.NET Core MVC based e-commerce web application developed for an online jewellery store. It allows customers to browse jewellery products, manage their shopping carts, place orders, and manage their profiles. Administrators can manage products, categories, orders, customers, and reviews.

## Technologies Used
- ASP.NET Core MVC 10
- C#
- HTML5
- CSS3
- JavaScript
- Bootstrap
- SQL Server
- Entity Framework Core
- Git and GitHub
- Docker

## Main Features

### Customer Features
- User Registration and Login
- Secure Password Hashing
- Customer Profile Management
- Delivery Address Management
- Browse and Search Products
- Product Filtering and Sorting
- Product Details and Reviews
- Wishlist Management
- Shopping Cart
- Checkout System
- Cash on Delivery
- Order History and Order Details

### Admin Features
- Admin Dashboard
- Product Management (CRUD)
- Category Management (CRUD)
- Order Management
- Order Status Updates
- Customer Management
- Review Approval and Rejection
- Sales Reports
- Inventory and Stock Management

## Database
The application uses Microsoft SQL Server with Entity Framework Core Code First approach and database migrations.

Database Name: `JewelleryStoreDB`

## Installation and Setup

1. Clone the repository:
   ```bash
   git clone https://github.com/zainabamjad187/EcommerceStore.git
   ```

2. Open `EcommerceStore.slnx` in Visual Studio.

3. Configure the SQL Server connection string in `appsettings.json`.

4. Open Package Manager Console and run:
   ```powershell
   Update-Database
   ```

5. Build and run the application using Visual Studio.

## Project Structure
- Controllers – Application controllers
- Models – Database models
- Data – Entity Framework database context
- Views – MVC Razor views
- Migrations – Database migrations
- wwwroot – CSS, JavaScript, and images

## Developer
Developed as an ASP.NET Core MVC E-Commerce project.
