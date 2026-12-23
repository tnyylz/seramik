import { redirect } from "next/navigation";
import { getServerSession } from "@/lib/auth-server";
import { UsersClient } from "@/components/admin/UsersClient";

export default async function AdminUsersPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const session = await getServerSession();
  if (!session.user?.roles.includes("Admin")) {
    redirect(`/${locale}/admin/403`);
  }
  return <UsersClient />;
}
