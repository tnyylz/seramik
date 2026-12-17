"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { Link, useRouter } from "@/i18n/routing";
import { authApi, fetchMe } from "@/lib/auth-api";

export function AuthNavStatus() {
  const t = useTranslations("nav");
  const router = useRouter();
  const queryClient = useQueryClient();

  const { data } = useQuery({
    queryKey: ["auth", "me"],
    queryFn: fetchMe,
  });

  const handleLogout = async () => {
    try {
      await authApi.logout();
    } finally {
      await queryClient.invalidateQueries({ queryKey: ["auth", "me"] });
      router.push("/");
      router.refresh();
    }
  };

  if (!data?.authenticated || !data.user) {
    return (
      <Link
        href="/giris"
        className="px-3 py-1.5 rounded-md border border-primary/40 text-xs sm:text-sm font-sans text-primary hover:bg-surface transition-colors"
      >
        {t("login")}
      </Link>
    );
  }

  const isPrivileged =
    data.user.roles.includes("Admin") || data.user.roles.includes("Staff");

  return (
    <div className="flex items-center gap-2 sm:gap-3 text-xs sm:text-sm font-sans">
      {isPrivileged && (
        <Link
          href="/admin"
          className="hidden sm:inline-block px-2.5 py-1 rounded-md bg-secondary/15 text-secondary hover:bg-secondary/25 transition-colors"
        >
          {t("admin")}
        </Link>
      )}
      <Link
        href="/hesabim"
        className="px-2.5 py-1.5 rounded-md bg-surface text-primary font-medium hover:bg-sage/40 transition-colors"
      >
        {t("account")}
      </Link>
      <button
        type="button"
        onClick={handleLogout}
        className="text-text-muted hover:text-primary transition-colors cursor-pointer"
      >
        {t("logout")}
      </button>
    </div>
  );
}
