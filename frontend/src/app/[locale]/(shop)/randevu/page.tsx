import { redirect } from "next/navigation";

export default async function LegacyRandevuRedirectPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  redirect(`/${locale}/atolye`);
}
