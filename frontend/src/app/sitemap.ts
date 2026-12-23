import type { MetadataRoute } from "next";

const SITE_URL = (process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000").replace(/\/$/, "");
const API_BASE = process.env.API_INTERNAL_URL ?? "http://localhost:5080";

const STATIC_PATHS = [
  "",
  "/urunler",
  "/atolye",
  "/blog",
  "/galeri",
  "/hakkimizda",
  "/hediye-ceki",
  "/ozel-siparis",
  "/sss",
  "/kvkk",
  "/mesafeli-satis",
  "/iade",
];

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  const entries: MetadataRoute.Sitemap = [];
  const now = new Date();

  for (const p of STATIC_PATHS) {
    for (const loc of ["tr", "en"]) {
      entries.push({
        url: `${SITE_URL}/${loc}${p}`,
        lastModified: now,
        changeFrequency: p === "" ? "daily" : "weekly",
        priority: p === "" ? 1.0 : 0.7,
      });
    }
  }

  try {
    const prodRes = await fetch(`${API_BASE}/api/v1/products?locale=tr&page=1&pageSize=200`, {
      next: { revalidate: 3600 },
    });
    if (prodRes.ok) {
      const data = (await prodRes.json()) as { items?: { slug: string }[] };
      for (const item of data.items ?? []) {
        entries.push({
          url: `${SITE_URL}/tr/urunler/${item.slug}`,
          lastModified: now,
          changeFrequency: "weekly",
          priority: 0.8,
        });
      }
    }
  } catch {
    // Backend kapalıyken build sırasında sessizce atla
  }

  try {
    const blogRes = await fetch(`${API_BASE}/api/v1/content/blog?locale=tr&page=1&pageSize=100`, {
      next: { revalidate: 3600 },
    });
    if (blogRes.ok) {
      const data = (await blogRes.json()) as { items?: { slug: string; publishedAt?: string }[] };
      for (const post of data.items ?? []) {
        entries.push({
          url: `${SITE_URL}/tr/blog/${post.slug}`,
          lastModified: post.publishedAt ? new Date(post.publishedAt) : now,
          changeFrequency: "monthly",
          priority: 0.6,
        });
      }
    }
  } catch {
    // Backend kapalıyken build sırasında sessizce atla
  }

  return entries;
}
