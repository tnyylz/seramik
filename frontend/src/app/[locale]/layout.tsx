import type { Metadata } from "next";
import { Inter, Playfair_Display } from "next/font/google";
import { NextIntlClientProvider } from "next-intl";
import { getMessages, getTranslations } from "next-intl/server";
import { routing } from "@/i18n/routing";
import { notFound } from "next/navigation";
import { QueryProvider } from "@/components/providers/QueryProvider";
import "../globals.css";

/* ─────────────────────────────────────────────────────────────────────────────
   Yazı tipleri — next/font ile kendi sunucudan yüklenir (Google CDN değil)
   CSS değişkenleri globals.css @theme'de --font-serif ve --font-sans ile eşleşir
   ─────────────────────────────────────────────────────────────────────────── */
const playfair = Playfair_Display({
  subsets: ["latin"],
  variable: "--font-playfair",
  display: "swap",
});

const inter = Inter({
  subsets: ["latin"],
  variable: "--font-inter",
  display: "swap",
});

/* ─────────────────────────────────────────────────────────────────────────────
   Metadata
   ─────────────────────────────────────────────────────────────────────────── */
export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const t = await getTranslations({ locale, namespace: "meta" });

  return {
    title: {
      template: `%s | ${t("siteName")}`,
      default: t("siteName"),
    },
    description: t("siteDescription"),
    metadataBase: new URL(
      process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000"
    ),
    alternates: {
      canonical: "/",
      languages: {
        tr: "/tr",
        en: "/en",
      },
    },
    openGraph: {
      type: "website",
      locale: locale === "en" ? "en_US" : "tr_TR",
      siteName: t("siteName"),
    },
    robots: {
      index: true,
      follow: true,
    },
  };
}

/* ─────────────────────────────────────────────────────────────────────────────
   Statik locale parametreleri — derleme zamanı bilinir
   ─────────────────────────────────────────────────────────────────────────── */
export function generateStaticParams() {
  return routing.locales.map((locale) => ({ locale }));
}

// next-intl sunucu fonksiyonları (getMessages, getTranslations) dinamik veri erişimi kullanır.
// Bu layout'un tüm locale'leri için blocking render'a izin veriyoruz.
// Daha iyi bir çözüm için Phase 1'de Suspense boundary'ler eklenecek.
export const instant = false;

/* ─────────────────────────────────────────────────────────────────────────────
   Layout
   ─────────────────────────────────────────────────────────────────────────── */
export default async function LocaleLayout({
  children,
  params,
}: {
  children: React.ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;

  // Geçersiz locale → 404
  if (!routing.locales.includes(locale as "tr" | "en")) {
    notFound();
  }

  // Sunucu tarafında çeviri mesajlarını yükle
  const messages = await getMessages();

  return (
    <html lang={locale} className={`${playfair.variable} ${inter.variable}`}>
      <body>
        <NextIntlClientProvider messages={messages}>
          <QueryProvider>{children}</QueryProvider>
        </NextIntlClientProvider>
      </body>
    </html>
  );
}
