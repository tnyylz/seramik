const API_BASE = process.env.API_INTERNAL_URL ?? "http://localhost:5080";

export interface PublicPageDto {
  slug: string;
  title: string;
  bodyMarkdown: string;
  renderedHtml: string;
  metaTitle?: string | null;
  metaDescription?: string | null;
}

export interface PublicBlogSummaryDto {
  id: string;
  title: string;
  slug: string;
  excerpt?: string | null;
  coverUrl?: string | null;
  publishedAt?: string | null;
}

export interface PublicBlogDetailDto {
  id: string;
  title: string;
  slug: string;
  excerpt?: string | null;
  renderedHtml: string;
  coverUrl?: string | null;
  metaTitle?: string | null;
  metaDescription?: string | null;
  publishedAt?: string | null;
}

export interface PublicGalleryItemDto {
  id: string;
  imageUrl: string;
  title: string;
  caption?: string | null;
  sortOrder: number;
}

export async function fetchCmsPage(slug: string, locale: string): Promise<PublicPageDto | null> {
  try {
    const res = await fetch(`${API_BASE}/api/v1/content/pages/${encodeURIComponent(slug)}?locale=${locale}`, {
      cache: "no-store",
    });
    if (!res.ok) return null;
    return (await res.json()) as PublicPageDto;
  } catch {
    return null;
  }
}

export async function fetchBlogList(locale: string): Promise<PublicBlogSummaryDto[]> {
  try {
    const res = await fetch(`${API_BASE}/api/v1/content/blog?locale=${locale}&page=1&pageSize=24`, {
      cache: "no-store",
    });
    if (!res.ok) return [];
    const data = (await res.json()) as { items: PublicBlogSummaryDto[] };
    return data.items ?? [];
  } catch {
    return [];
  }
}

export async function fetchBlogPost(slug: string, locale: string): Promise<PublicBlogDetailDto | null> {
  try {
    const res = await fetch(`${API_BASE}/api/v1/content/blog/${encodeURIComponent(slug)}?locale=${locale}`, {
      cache: "no-store",
    });
    if (!res.ok) return null;
    return (await res.json()) as PublicBlogDetailDto;
  } catch {
    return null;
  }
}

export async function fetchGalleryItems(locale: string): Promise<PublicGalleryItemDto[]> {
  try {
    const res = await fetch(`${API_BASE}/api/v1/content/gallery?locale=${locale}`, {
      cache: "no-store",
    });
    if (!res.ok) return [];
    return (await res.json()) as PublicGalleryItemDto[];
  } catch {
    return [];
  }
}
