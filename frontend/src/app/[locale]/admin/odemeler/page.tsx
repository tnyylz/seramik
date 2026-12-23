import { getServerSession } from "@/lib/auth-server";
import { PaymentsClient } from "@/components/admin/PaymentsClient";

export default async function AdminPaymentsPage() {
  const session = await getServerSession();
  const isAdmin = Boolean(session.user?.roles.includes("Admin"));
  return <PaymentsClient isAdmin={isAdmin} />;
}
