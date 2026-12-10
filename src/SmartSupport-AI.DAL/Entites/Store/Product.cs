namespace SmartSupport_AI.DAL.Entites
{
    public class Product
    {
        public int ProductId { get; set; }

        public int ProductCategoryId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        // Material and place of origin are shown on the product page (e.g. "Walnut wood", "Khan el-Khalili, Cairo").
        public string Material { get; set; } = string.Empty;

        public string Origin { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public int Stock { get; set; }

        public string ImageUrl { get; set; } = string.Empty;

        public bool IsFeatured { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public ProductCategory Category { get; set; } = null!;
    }
}
