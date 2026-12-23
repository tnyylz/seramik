import type { MetadataRoute } from "next";

export default function robots(): MetadataRoute.Robots {
  const siteUrl = (process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000").replace(/\/$/, "");
  return {
    rules: [
      {
        userAgent: "*",
        allow: "/",
        disallow: [
          "/tr/admin",
          "/en/admin",
          "/tr/hesabim",
          "/en/hesabim",
          "/tr/sepet",
          "/en/sepet",
          "/tr/odeme",
          "/en/odeme",
          "/api/",
        ],
      },
    ],
    sitemap: `${siteUrl}/sitemap.xml`,
  };
}
