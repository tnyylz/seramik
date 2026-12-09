using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Catalog;

public enum ProductType
{
    Unique,   // Tek seferlik el yapımı parça (yalnızca 1 adet)
    Multiple  // Çok adetli üretim
}

public class Category : BaseEntity, ISoftDelete
{
    public Guid? ParentCategoryId { get; set; }
    public Category? ParentCategory { get; set; }
    public ICollection<Category> SubCategories { get; set; } = new List<Category>();

    public string? ImageStorageKey { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }

    public ICollection<CategoryTranslation> Translations { get; set; } = new List<CategoryTranslation>();
    public ICollection<Product> Products { get; set; } = new List<Product>();
}

public class CategoryTranslation : BaseEntity
{
    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public string Locale { get; set; } = "tr"; // "tr" | "en"
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
}

public class Product : BaseEntity, ISoftDelete
{
    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public ProductType ProductType { get; set; } = ProductType.Multiple;
    public bool PreOrderEnabled { get; set; }
    public int? EstimatedProductionDays { get; set; }

    public decimal BasePrice { get; set; }
    public string Currency { get; set; } = "TRY";

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }

    public ICollection<ProductTranslation> Translations { get; set; } = new List<ProductTranslation>();
    public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
    public ICollection<ProductTag> ProductTags { get; set; } = new List<ProductTag>();
    public ICollection<CollectionProduct> CollectionProducts { get; set; } = new List<CollectionProduct>();
}

public class ProductTranslation : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public string Locale { get; set; } = "tr";
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
}

public class ProductVariant : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public string Sku { get; set; } = string.Empty;
    public string OptionName { get; set; } = string.Empty;  // ör. "Renk", "Boyut"
    public string OptionValue { get; set; } = string.Empty; // ör. "Kobalt Mavi", "Geniş"

    public decimal Price { get; set; }
    public string Currency { get; set; } = "TRY";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
}

public class ProductImage : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public Guid? ProductVariantId { get; set; }
    public ProductVariant? ProductVariant { get; set; }

    public string StorageKey { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
    public string? AltTextTr { get; set; }
    public string? AltTextEn { get; set; }
    public int SortOrder { get; set; }
    public bool IsPrimary { get; set; }
}

public class Tag : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;

    public ICollection<ProductTag> ProductTags { get; set; } = new List<ProductTag>();
}

public class ProductTag
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}

public class Collection : BaseEntity, ISoftDelete
{
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public bool IsDeleted { get; set; }

    public ICollection<CollectionTranslation> Translations { get; set; } = new List<CollectionTranslation>();
    public ICollection<CollectionProduct> CollectionProducts { get; set; } = new List<CollectionProduct>();
}

public class CollectionTranslation : BaseEntity
{
    public Guid CollectionId { get; set; }
    public Collection Collection { get; set; } = null!;

    public string Locale { get; set; } = "tr";
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class CollectionProduct
{
    public Guid CollectionId { get; set; }
    public Collection Collection { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public int SortOrder { get; set; }
}
