import { Suspense } from "react";
import { SiteHeader } from "@/components/layout/SiteHeader";
import { SiteFooter } from "@/components/layout/SiteFooter";
import { BookingResultClient } from "@/components/bookings/BookingResultClient";

export default async function BookingResultPage({
  params,
}: {
  params: Promise<{ locale: string; referans: string }>;
}) {
  const { locale, referans } = await params;

  return (
    <div className="min-h-screen flex flex-col bg-background text-text">
      <SiteHeader locale={locale} />
      <main className="flex-1 w-full px-4 sm:px-6 lg:px-8 py-12">
        <Suspense fallback={<p className="text-center text-sm text-text-muted">...</p>}>
          <BookingResultClient referenceCode={referans} />
        </Suspense>
      </main>
      <SiteFooter locale={locale} />
    </div>
  );
}
