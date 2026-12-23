import { CustomOrderDetailClient } from "@/components/admin/CustomOrderDetailClient";

export default async function AdminCustomOrderDetailPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  return <CustomOrderDetailClient id={id} />;
}
