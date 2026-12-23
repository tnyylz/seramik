import { ApiError } from "./auth-api";

export type BookingPaymentMode = "full" | "deposit" | "none";
export type DepositType = "fixed" | "percentage";

export interface ServiceSummaryDto {
  id: string;
  slug: string;
  name: string;
  description?: string | null;
  locationId?: string | null;
  locationName?: string | null;
  paymentMode: BookingPaymentMode;
  depositType?: DepositType | null;
  depositAmount?: number | null;
  price: number;
  currency: string;
  durationMinutes: number;
  defaultCapacity: number;
  cancellationHours: number;
  requiresApproval: boolean;
}

export interface ServiceSessionDto {
  id: string;
  serviceId: string;
  locationId?: string | null;
  locationName?: string | null;
  startsAt: string;
  endsAt: string;
  capacity: number;
  bookedCount: number;
  remainingCapacity: number;
  isActive: boolean;
}

export interface ServiceDetailDto extends ServiceSummaryDto {
  metaTitle?: string | null;
  metaDescription?: string | null;
  locationAddress?: string | null;
  locationCity?: string | null;
  upcomingSessions: ServiceSessionDto[];
}

export interface BookingDto {
  id: string;
  referenceCode: string;
  sessionId: string;
  serviceId: string;
  serviceName: string;
  serviceSlug: string;
  locationId?: string | null;
  locationName?: string | null;
  locationAddress?: string | null;
  startsAt: string;
  endsAt: string;
  partySize: number;
  priceSnapshot: number;
  depositAmountSnapshot?: number | null;
  payableOnlineAmount: number;
  currency: string;
  paymentModeSnapshot: BookingPaymentMode;
  status: string;
  depositPaid: boolean;
  canCustomerCancel: boolean;
  cancellationHours: number;
  contactName: string;
  contactEmail: string;
  contactPhone: string;
  notes?: string | null;
  expiresAt?: string | null;
  cancelledAt?: string | null;
  cancellationReason?: string | null;
  createdAt: string;
}

const API_INTERNAL_URL = process.env.API_INTERNAL_URL ?? "http://localhost:5080";

async function getCsrf(): Promise<string> {
  const res = await fetch("/api/v1/auth/csrf", { credentials: "include", cache: "no-store" });
  if (!res.ok) throw new ApiError(res.status, "CSRF token alınamadı.");
  const data = (await res.json()) as { token: string };
  return data.token;
}

async function parseError(res: Response): Promise<never> {
  let msg = "İşlem başarısız oldu.";
  try {
    const err = (await res.json()) as { detail?: string; title?: string };
    msg = err.detail || err.title || msg;
  } catch {
    // ignore
  }
  throw new ApiError(res.status, msg);
}

export async function fetchServicesServer(locale: string): Promise<ServiceSummaryDto[]> {
  try {
    const res = await fetch(`${API_INTERNAL_URL}/api/v1/services?locale=${encodeURIComponent(locale)}`, {
      cache: "no-store",
    });
    if (!res.ok) return [];
    return (await res.json()) as ServiceSummaryDto[];
  } catch {
    return [];
  }
}

export async function fetchServiceBySlugServer(slug: string, locale: string): Promise<ServiceDetailDto | null> {
  try {
    const res = await fetch(
      `${API_INTERNAL_URL}/api/v1/services/${encodeURIComponent(slug)}?locale=${encodeURIComponent(locale)}`,
      { cache: "no-store" }
    );
    if (!res.ok) return null;
    return (await res.json()) as ServiceDetailDto;
  } catch {
    return null;
  }
}

export const bookingsApi = {
  create: async (payload: {
    sessionId: string;
    partySize: number;
    contactName: string;
    contactEmail: string;
    contactPhone: string;
    notes?: string | null;
    locale: string;
  }): Promise<BookingDto> => {
    const csrf = await getCsrf();
    const res = await fetch("/api/v1/bookings", {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
      body: JSON.stringify(payload),
    });
    if (!res.ok) await parseError(res);
    return (await res.json()) as BookingDto;
  },

  listMine: async (locale: string): Promise<BookingDto[]> => {
    const res = await fetch(`/api/v1/bookings?locale=${encodeURIComponent(locale)}`, {
      credentials: "include",
      cache: "no-store",
    });
    if (!res.ok) return [];
    return (await res.json()) as BookingDto[];
  },

  getByReference: async (referenceCode: string, locale: string, guestEmail?: string): Promise<BookingDto | null> => {
    const qs = new URLSearchParams({ locale });
    if (guestEmail) qs.set("guestEmail", guestEmail);
    const res = await fetch(`/api/v1/bookings/${encodeURIComponent(referenceCode)}?${qs.toString()}`, {
      credentials: "include",
      cache: "no-store",
    });
    if (!res.ok) return null;
    return (await res.json()) as BookingDto;
  },

  cancel: async (referenceCode: string, payload: { reason?: string | null; guestEmail?: string | null; locale: string }) => {
    const csrf = await getCsrf();
    const res = await fetch(`/api/v1/bookings/${encodeURIComponent(referenceCode)}/cancel`, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
      body: JSON.stringify(payload),
    });
    if (!res.ok) await parseError(res);
    return (await res.json()) as BookingDto;
  },
};
