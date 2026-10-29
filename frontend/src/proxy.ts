import createMiddleware from "next-intl/middleware";
import { routing } from "./i18n/routing";
import { NextRequest } from "next/server";

const intlMiddleware = createMiddleware(routing);

export default function middleware(request: NextRequest) {
  const { pathname } = request.nextUrl;

  // Şu yolları next-intl'den hariç tut:
  //   /api/**   → Next.js API route handler'ları (gelecekte kullanılabilir)
  //   /media/** → Backend'den proxy'lenen statik dosyalar
  //   /_next/** → Next.js dahili dosyaları
  //   /favicon.ico, /robots.txt vb.
  const shouldSkip =
    pathname.startsWith("/api/") ||
    pathname.startsWith("/media/") ||
    pathname.startsWith("/_next/") ||
    pathname.startsWith("/_vercel/") ||
    /\.(.+)$/.test(pathname); // Uzantılı dosyalar (favicon.ico, sitemap.xml vb.)

  if (shouldSkip) {
    return; // undefined döndürmek Next.js'i normal akışa yönlendirir
  }

  return intlMiddleware(request);
}

export const config = {
  // Middleware'in çalışacağı yollar
  // next-intl docs'tan alınmış önerilen pattern
  matcher: [
    // Tüm yollar hariç Next.js dahili ve statik dosyalar
    "/((?!_next|_vercel|.*\\..*).*)",
  ],
};
