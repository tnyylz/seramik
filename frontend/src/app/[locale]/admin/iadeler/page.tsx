import { redirect } from "next/navigation";
import { getServerSession } from "@/lib/auth-server";
import { RefundsClient } from "@/components/admin/RefundsClient";

export default async function AdminRefundsPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const session = await getServerSession();
  if (!session.user?.roles.includes("Admin")) {
    redirect(`/${locale}/admin/403`);
  }
  return <RefundsClient />;
}
