import { ApiError } from "./auth-api";

export interface CustomOrderAttachmentDto {
  id: string;
  originalFileName: string;
  contentType: string;
  fileSizeBytes: number;
  createdAt: string;
}

export interface CustomOrderQuoteDto {
  id: string;
  quoteNumber: string;
  amount: number;
  currency: string;
  estimatedProductionDays: number;
  validUntil: string;
  note?: string | null;
  status: string;
  createdAt: string;
}

export interface CustomOrderStatusHistoryDto {
  id: string;
  fromStatus: string;
  toStatus: string;
  note?: string | null;
  actorId?: string | null;
  createdAt: string;
}

export interface CustomOrderSummaryDto {
  id: string;
  requestNumber: string;
  status: string;
  descriptionPreview: string;
  desiredDate?: string | null;
  budgetMin?: number | null;
  budgetMax?: number | null;
  currency: string;
  linkedOrderId?: string | null;
  linkedOrderNumber?: string | null;
  attachmentCount: number;
  quoteCount: number;
  createdAt: string;
}

export interface CustomOrderDetailDto {
  id: string;
  requestNumber: string;
  userId?: string | null;
  customerEmail?: string | null;
  customerName?: string | null;
  description: string;
  desiredDate?: string | null;
  budgetMin?: number | null;
  budgetMax?: number | null;
  currency: string;
  status: string;
  linkedOrderId?: string | null;
  linkedOrderNumber?: string | null;
  attachments: CustomOrderAttachmentDto[];
  quotes: CustomOrderQuoteDto[];
  statusHistory: CustomOrderStatusHistoryDto[];
  createdAt: string;
  updatedAt?: string | null;
}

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

export const customOrdersApi = {
  create: async (formData: FormData): Promise<CustomOrderDetailDto> => {
    const csrf = await getCsrf();
    const res = await fetch("/api/v1/custom-orders", {
      method: "POST",
      credentials: "include",
      headers: { "X-XSRF-TOKEN": csrf },
      body: formData,
    });
    if (!res.ok) await parseError(res);
    return (await res.json()) as CustomOrderDetailDto;
  },

  listMine: async (): Promise<CustomOrderSummaryDto[]> => {
    const res = await fetch("/api/v1/custom-orders", { credentials: "include", cache: "no-store" });
    if (!res.ok) return [];
    return (await res.json()) as CustomOrderSummaryDto[];
  },

  getDetail: async (id: string): Promise<CustomOrderDetailDto> => {
    const res = await fetch(`/api/v1/custom-orders/${encodeURIComponent(id)}`, {
      credentials: "include",
      cache: "no-store",
    });
    if (!res.ok) await parseError(res);
    return (await res.json()) as CustomOrderDetailDto;
  },

  acceptQuote: async (requestId: string, quoteId: string, locale: string) => {
    const csrf = await getCsrf();
    const res = await fetch(
      `/api/v1/custom-orders/${encodeURIComponent(requestId)}/quotes/${encodeURIComponent(quoteId)}/accept`,
      {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
        body: JSON.stringify({ shippingAddressId: null, locale }),
      }
    );
    if (!res.ok) await parseError(res);
    return (await res.json()) as {
      requestId: string;
      requestNumber: string;
      orderId: string;
      orderNumber: string;
    };
  },

  rejectQuote: async (requestId: string, quoteId: string, reason?: string) => {
    const csrf = await getCsrf();
    const res = await fetch(
      `/api/v1/custom-orders/${encodeURIComponent(requestId)}/quotes/${encodeURIComponent(quoteId)}/reject`,
      {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
        body: JSON.stringify({ reason: reason || null }),
      }
    );
    if (!res.ok) await parseError(res);
    return (await res.json()) as CustomOrderDetailDto;
  },

  cancel: async (requestId: string, reason?: string) => {
    const csrf = await getCsrf();
    const res = await fetch(`/api/v1/custom-orders/${encodeURIComponent(requestId)}/cancel`, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
      body: JSON.stringify({ reason: reason || null }),
    });
    if (!res.ok) await parseError(res);
    return (await res.json()) as CustomOrderDetailDto;
  },
};
