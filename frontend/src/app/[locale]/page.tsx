import { useTranslations } from "next-intl";
import { Link } from "@/i18n/routing";

export default function HomePage() {
  const t = useTranslations("home");

  return (
    <main className="min-h-screen flex flex-col items-center justify-center bg-background">
      <div className="text-center max-w-2xl px-6">
        {/* Logo / site adı */}
        <h1 className="font-serif text-5xl text-primary mb-4">
          {t("title")}
        </h1>
        <p className="text-text-muted text-lg mb-8">{t("subtitle")}</p>

        {/* Geçici placeholder bağlantılar */}
        <div className="flex gap-4 justify-center flex-wrap">
          <Link
            href="/urunler"
            className="px-6 py-3 bg-primary text-white rounded-md font-sans hover:bg-primary-dark transition-colors"
          >
            {t("shopLink")}
          </Link>
          <Link
            href="/randevu"
            className="px-6 py-3 border border-primary text-primary rounded-md font-sans hover:bg-surface transition-colors"
          >
            {t("bookingLink")}
          </Link>
        </div>

        {/* Faz göstergesi — development'ta görünür */}
        {process.env.NODE_ENV === "development" && (
          <p className="mt-12 text-xs text-sage font-sans">
            Faz 0 — İskelet · Backend:{" "}
            <a
              href="http://localhost:5080/health"
              target="_blank"
              rel="noreferrer"
              className="underline hover:text-primary"
            >
              /health
            </a>{" "}
            ·{" "}
            <a
              href="http://localhost:5080/swagger"
              target="_blank"
              rel="noreferrer"
              className="underline hover:text-primary"
            >
              Swagger
            </a>
          </p>
        )}
      </div>
    </main>
  );
}
