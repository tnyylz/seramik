import type { NextConfig } from "next";
import createNextIntlPlugin from "next-intl/plugin";

const withNextIntl = createNextIntlPlugin("./src/i18n/request.ts");

const nextConfig: NextConfig = {
  cacheComponents: true,
  partialPrefetching: true,

  // ─────────────────────────────────────────────────────────────────────────
  // Görseller — WebP/AVIF optimizasyonu
  // ─────────────────────────────────────────────────────────────────────────
  images: {
    formats: ["image/avif", "image/webp"],
    // Backend /media yolu üzerinden sunulan görseller için
    remotePatterns: [],
  },

  // ─────────────────────────────────────────────────────────────────────────
  // Rewrites — tek origin, çerezler first-party olarak çalışır
  //   /api/**   → Backend API (ASP.NET Core)
  //   /media/** → Backend statik dosya sunumu (WebP varyantlar)
  // API_INTERNAL_URL env değişkeninden okunur; varsayılan: http://localhost:5080
  // ─────────────────────────────────────────────────────────────────────────
  async rewrites() {
    const backendUrl =
      process.env.API_INTERNAL_URL ?? "http://localhost:5080";

    return [
      {
        source: "/api/:path*",
        destination: `${backendUrl}/api/:path*`,
      },
      {
        source: "/media/:path*",
        destination: `${backendUrl}/media/:path*`,
      },
    ];
  },

  // ─────────────────────────────────────────────────────────────────────────
  // Güvenlik başlıkları — sayfa yanıtları için
  // API yanıtlarının başlıkları backend SecurityHeadersMiddleware'de yönetilir
  // CSP Phase 0'da Report-Only; Phase 9'da Content-Security-Policy'e geçilecek
  // ─────────────────────────────────────────────────────────────────────────
  async headers() {
    return [
      {
        source: "/(.*)",
        headers: [
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "X-Frame-Options", value: "DENY" },
          { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
          {
            key: "Permissions-Policy",
            value: "camera=(), microphone=(), geolocation=(), payment=()",
          },
          // CSP Report-Only — Phase 9'da Content-Security-Policy'e taşınacak
          {
            key: "Content-Security-Policy-Report-Only",
            value: [
              "default-src 'self'",
              "script-src 'self' 'unsafe-inline' 'unsafe-eval'", // Next.js dev için; prod'da kısıtlanacak
              "style-src 'self' 'unsafe-inline'",
              "img-src 'self' data: blob:",
              "font-src 'self'",
              "connect-src 'self'",
              "frame-ancestors 'none'",
            ].join("; "),
          },
        ],
      },
    ];
  },

  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default withNextIntl(nextConfig);
