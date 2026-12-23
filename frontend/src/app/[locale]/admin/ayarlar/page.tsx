import { redirect } from "next/navigation";
import { getServerSession } from "@/lib/auth-server";
import { SettingsClient } from "@/components/admin/SettingsClient";

export default async function AdminSettingsPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const session = await getServerSession();
  if (!session.user?.roles.includes("Admin")) {
    redirect(`/${locale}/admin/403`);
  }
  return <SettingsClient />;
}
