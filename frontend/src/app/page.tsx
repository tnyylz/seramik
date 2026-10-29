import { redirect } from "next/navigation";

/**
 * / yoluna gelen istekleri /tr'ye yönlendirir.
 * next-intl middleware bunu normalde halleder; bu sayfa ek güvence sağlar.
 */
export default function RootPage() {
  redirect("/tr");
}
