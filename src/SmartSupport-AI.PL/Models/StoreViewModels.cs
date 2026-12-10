using System.ComponentModel.DataAnnotations;
using SmartSupport_AI.BLL.DTOs.Store;
using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.PL.Models
{
    // Plain view models: each one carries exactly what its Razor view needs.

    public class HomeViewModel
    {
        public List<ProductCategory> Categories { get; set; } = new();
        public List<Product> Featured { get; set; } = new();
        public List<Product> Newest { get; set; } = new();
    }

    public class ShopViewModel
    {
        public List<ProductCategory> Categories { get; set; } = new();
        public ProductListResult Result { get; set; } = new();
        public string? Category { get; set; }
        public string? Search { get; set; }
        public string? Sort { get; set; }
    }

    public class ProductDetailsViewModel
    {
        public Product Product { get; set; } = null!;
        public List<Product> Related { get; set; } = new();
    }

    public class CartViewModel
    {
        public List<CartLine> Lines { get; set; } = new();
        public decimal Subtotal => Lines.Sum(l => l.LineTotal);
    }

    public class CheckoutForm
    {
        [Required(ErrorMessage = "Please enter your full name.")]
        [StringLength(200)]
        public string FullName { get; set; } = string.Empty;

        // Egyptian mobile number: 01 + 0/1/2/5 + 8 digits (or +20 in front).
        [Required(ErrorMessage = "Please enter your phone number.")]
        [RegularExpression(@"^(\+20|0020|0)?1[0125][0-9]{8}$", ErrorMessage = "Enter a valid Egyptian mobile number, e.g. 01012345678.")]
        public string Phone { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please choose your governorate.")]
        public string Governorate { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your city or district.")]
        [StringLength(100)]
        public string City { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your street address.")]
        [StringLength(500)]
        public string Address { get; set; } = string.Empty;
    }

    public class CheckoutViewModel
    {
        public CheckoutForm Form { get; set; } = new();
        public CartViewModel Cart { get; set; } = new();
        public decimal ShippingFee { get; set; }
        public string? Error { get; set; }
    }

    public class TrackViewModel
    {
        public string? OrderNumber { get; set; }
        public string? Phone { get; set; }
        public TrackingResult? Result { get; set; }
        public bool Searched { get; set; }
    }

    public class ManageProductForm
    {
        public int ProductId { get; set; }
        public decimal Price { get; set; }
        public int Stock { get; set; }
        public bool IsActive { get; set; }
        public bool IsFeatured { get; set; }
    }
}
