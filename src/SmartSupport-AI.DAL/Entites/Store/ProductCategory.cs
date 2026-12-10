namespace SmartSupport_AI.DAL.Entites
{
    // A shop section, for example "Wooden Frames" or "Brass & Copper".
    public class ProductCategory
    {
        public int ProductCategoryId { get; set; }

        public string Name { get; set; } = string.Empty;

        // Short name used in the address bar, e.g. /Shop?category=frames
        public string Slug { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public ICollection<Product> Products { get; set; } = new List<Product>();
    }
}
