import { ApiError } from "./auth-api";

export interface CartItemDto {
  id: string;
  productId: string;
  productVariantId?: string | null;
  productName: string;
  productSlug: string;
  variantName?: string | null;
  imageUrl?: string | null;
  productType: "unique" | "multiple";
  preOrderEnabled: boolean;
  estimatedProductionDays?: number | null;
  quantity: number;
  unitPriceSnapshot: number;
  currentUnitPrice: number;
  priceChanged: boolean;
  currency: string;
  reservationExpiresAt?: string | null;
}

export interface CartDto {
  id: string;
  items: CartItemDto[];
  subtotal: number;
  shippingCost: number;
  freeShippingThreshold: number;
  total: number;
  currency: string;
  earliestReservationExpiresAt?: string | null;
}

export interface AddressDto {
  id: string;
  firstName: string;
  lastName: string;
  phone: string;
  addressLine1: string;
  addressLine2?: string | null;
  city: string;
  district: string;
  postalCode?: string | null;
  country: string;
  isDefault: boolean;
}

export interface AddressSnapshotInput {
  firstName: string;
  lastName: string;
  phone: string;
  addressLine1: string;
  addressLine2?: string | null;
  city: string;
  district: string;
  postalCode?: string | null;
}

export interface OrderSummaryDto {
  id: string;
  orderNumber: string;
  status: string;
  subtotal: number;
  shippingCost: number;
  totalAmount: number;
  currency: string;
  createdAt: string;
}

export interface OrderDetailDto {
  id: string;
  orderNumber: string;
  status: string;
  contactEmail: string;
  contactPhone: string;
  subtotal: number;
  shippingCost: number;
  discountAmount: number;
  giftCardAmount: number;
  totalAmount: number;
  currency: string;
  isGiftWrapped: boolean;
  giftNote?: string | null;
  legalConsentAcceptedAt?: string | null;
  legalDocumentVersion?: string | null;
  shippingAddress: AddressSnapshotInput;
  billingAddress: AddressSnapshotInput;
  items: {
    id: string;
    productName: string;
    variantName?: string | null;
    imageUrl?: string | null;
    unitPrice: number;
    quantity: number;
    totalPrice: number;
    currency: string;
  }[];
  createdAt: string;
}

async function getCsrf(): Promise<string> {
  const res = await fetch("/api/v1/auth/csrf", { credentials: "include", cache: "no-store" });
  if (!res.ok) throw new ApiError(res.status, "CSRF token alınamadı.");
  const data = (await res.json()) as { token: string };
  return data.token;
}

async function mutateJson<T>(url: string, method: "POST" | "PATCH" | "PUT" | "DELETE", body?: unknown): Promise<T> {
  const csrf = await getCsrf();
  const res = await fetch(url, {
    method,
    credentials: "include",
    headers: {
      ...(body !== undefined ? { "Content-Type": "application/json" } : {}),
      "X-XSRF-TOKEN": csrf,
    },
    ...(body !== undefined ? { body: JSON.stringify(body) } : {}),
  });

  if (!res.ok) {
    let msg = "İşlem başarısız oldu.";
    try {
      const err = (await res.json()) as { detail?: string; title?: string };
      msg = err.detail || err.title || msg;
    } catch {
      // ignore
    }
    throw new ApiError(res.status, msg);
  }

  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export const cartApi = {
  get: async (locale: string): Promise<CartDto> => {
    const res = await fetch(`/api/v1/cart?locale=${encodeURIComponent(locale)}`, {
      credentials: "include",
      cache: "no-store",
    });
    if (!res.ok) throw new ApiError(res.status, "Sepet alınamadı.");
    return (await res.json()) as CartDto;
  },
  addItem: (data: { productId: string; productVariantId?: string | null; quantity?: number }, locale: string) =>
    mutateJson<CartDto>(`/api/v1/cart/items?locale=${encodeURIComponent(locale)}`, "POST", data),
  updateQty: (id: string, quantity: number, locale: string) =>
    mutateJson<CartDto>(`/api/v1/cart/items/${id}?locale=${encodeURIComponent(locale)}`, "PATCH", { quantity }),
  removeItem: (id: string, locale: string) =>
    mutateJson<CartDto>(`/api/v1/cart/items/${id}?locale=${encodeURIComponent(locale)}`, "DELETE"),
};

export const addressesApi = {
  list: async (): Promise<AddressDto[]> => {
    const res = await fetch("/api/v1/addresses", { credentials: "include", cache: "no-store" });
    if (!res.ok) return [];
    return (await res.json()) as AddressDto[];
  },
  create: (data: Omit<AddressDto, "id" | "country">) =>
    mutateJson<{ id: string }>("/api/v1/addresses", "POST", data),
  remove: (id: string) => mutateJson<void>(`/api/v1/addresses/${id}`, "DELETE"),
};

export const ordersApi = {
  checkout: (payload: {
    contactEmail: string;
    contactPhone: string;
    shippingAddressId?: string | null;
    shippingAddress?: AddressSnapshotInput | null;
    billingSameAsShipping: boolean;
    billingAddress?: AddressSnapshotInput | null;
    isGiftWrapped: boolean;
    giftNote?: string | null;
    acceptedDistanceSales: boolean;
    acceptedPreInformation: boolean;
    locale: string;
    discountCode?: string | null;
    giftCardCode?: string | null;
  }) => mutateJson<OrderDetailDto>("/api/v1/checkout", "POST", payload),

  listMine: async (): Promise<OrderSummaryDto[]> => {
    const res = await fetch("/api/v1/orders", { credentials: "include", cache: "no-store" });
    if (!res.ok) return [];
    return (await res.json()) as OrderSummaryDto[];
  },

  getByNumber: async (orderNumber: string, email?: string): Promise<OrderDetailDto | null> => {
    const qs = email ? `?email=${encodeURIComponent(email)}` : "";
    const res = await fetch(`/api/v1/orders/${encodeURIComponent(orderNumber)}${qs}`, {
      credentials: "include",
      cache: "no-store",
    });
    if (!res.ok) return null;
    return (await res.json()) as OrderDetailDto;
  },

  cancel: (orderNumber: string, email?: string) => {
    const qs = email ? `?email=${encodeURIComponent(email)}` : "";
    return mutateJson<void>(`/api/v1/orders/${encodeURIComponent(orderNumber)}/cancel${qs}`, "POST");
  },

  requestRefund: (orderNumber: string, reason: string, guestEmail?: string | null) =>
    mutateJson<{ id: string }>(
      `/api/v1/orders/${encodeURIComponent(orderNumber)}/refund-request`,
      "POST",
      { reason, guestEmail: guestEmail ?? null }
    ),
};

export const paymentsApi = {
  initializeIyzico: (data: {
    orderNumber?: string | null;
    bookingReferenceCode?: string | null;
    guestEmail?: string | null;
    locale: string;
  }) =>
    mutateJson<{ referenceNumber: string; token: string; paymentPageUrl: string }>(
      "/api/v1/payments/iyzico/initialize",
      "POST",
      data
    ),
};
