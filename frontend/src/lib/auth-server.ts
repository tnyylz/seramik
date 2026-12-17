import { cookies } from "next/headers";
import type { MeResponse } from "./auth-api";

const API_BASE = process.env.API_INTERNAL_URL ?? "http://localhost:5080";

export async function getServerSession(): Promise<MeResponse> {
  try {
    const cookieStore = await cookies();
    const cookieHeader = cookieStore
      .getAll()
      .map((c) => `${c.name}=${c.value}`)
      .join("; ");

    if (!cookieHeader) {
      return { authenticated: false, user: null };
    }

    const res = await fetch(`${API_BASE}/api/v1/auth/me`, {
      headers: {
        Cookie: cookieHeader,
      },
      cache: "no-store",
    });

    if (!res.ok) {
      return { authenticated: false, user: null };
    }

    return (await res.json()) as MeResponse;
  } catch {
    return { authenticated: false, user: null };
  }
}
