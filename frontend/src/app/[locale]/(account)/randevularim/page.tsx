import { redirect } from "next/navigation";

export default async function BookingsRedirectPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  redirect(`/${locale}/hesabim/randevularim`);
}
