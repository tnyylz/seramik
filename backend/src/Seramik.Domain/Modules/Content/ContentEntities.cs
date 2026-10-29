using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Content;

public class Page : BaseEntity, ISoftDelete
{
    public string Slug { get; set; } = string.Empty;
    public bool IsPublished { get; set; } = true;
    public DateTimeOffset? PublishedAt { get; set; }
    public bool IsDeleted { get; set; }

    public ICollection<PageTranslation> Translations { get; set; } = new List<PageTranslation>();
}

public class PageTranslation : BaseEntity
{
    public Guid PageId { get; set; }
    public Page Page { get; set; } = null!;

    public string Locale { get; set; } = "tr";
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
}

public class BlogPost : BaseEntity, ISoftDelete
{
    public Guid AuthorId { get; set; }
    public string? FeaturedImageStorageKey { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public bool IsDeleted { get; set; }

    public ICollection<BlogPostTranslation> Translations { get; set; } = new List<BlogPostTranslation>();
}

public class BlogPostTranslation : BaseEntity
{
    public Guid BlogPostId { get; set; }
    public BlogPost BlogPost { get; set; } = null!;

    public string Locale { get; set; } = "tr";
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Excerpt { get; set; }
    public string Body { get; set; } = string.Empty;
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
}

public class GalleryItem : BaseEntity, ISoftDelete
{
    public string StorageKey { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; } = true;
    public bool IsDeleted { get; set; }

    public ICollection<GalleryItemTranslation> Translations { get; set; } = new List<GalleryItemTranslation>();
}

public class GalleryItemTranslation : BaseEntity
{
    public Guid GalleryItemId { get; set; }
    public GalleryItem GalleryItem { get; set; } = null!;

    public string Locale { get; set; } = "tr";
    public string Title { get; set; } = string.Empty;
    public string? Caption { get; set; }
}
