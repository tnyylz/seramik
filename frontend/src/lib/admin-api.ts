import { ApiError } from "./auth-api";

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface LowStockAlertDto {
  productId: string;
  productVariantId: string | null;
  productName: string;
  variantLabel: string | null;
  sku: string | null;
  quantityOnHand: number;
  quantityReserved: number;
  availableQuantity: number;
}

export interface UpcomingSessionSummaryDto {
  sessionId: string;
  serviceTitle: string;
  locationName: string | null;
  startsAt: string;
  endsAt: string;
  capacity: number;
  bookedCount: number;
}

export interface AdminDashboardDto {
  todayOrderCount: number;
  todayRevenue: number;
  weekOrderCount: number;
  weekRevenue: number;
  pendingPaymentsCount: number;
  pendingReviewsCount: number;
  pendingCustomOrdersCount: number;
  pendingBookingsCount: number;
  lowStockThreshold: number;
  lowStockCount: number;
  lowStockItems: LowStockAlertDto[];
  upcomingSessions: UpcomingSessionSummaryDto[];
}

export type ProductType = 0 | 1; // 0 = Unique, 1 = Multiple

export interface TranslationInputDto {
  locale: "tr" | "en";
  name: string;
  slug: string;
  description?: string | null;
  metaTitle?: string | null;
  metaDescription?: string | null;
}

export interface AdminProductListItemDto {
  id: string;
  nameTr: string;
  slugTr: string;
  productType: ProductType | "Unique" | "Multiple";
  preOrderEnabled: boolean;
  basePrice: number;
  currency: string;
  isActive: boolean;
  sortOrder: number;
  categoryId: string;
  categoryNameTr: string;
  availableStock: number;
  reservedStock: number;
  variantCount: number;
  thumbnailUrl: string | null;
}

export interface ProductVariantDto {
  id: string;
  sku: string;
  optionName: string;
  optionValue: string;
  price: number;
  currency: string;
  availableStock: number;
  isActive: boolean;
  sortOrder: number;
}

export interface AdminProductImageDto {
  id: string;
  storageKey: string;
  url400: string;
  url800: string;
  width: number;
  height: number;
  altTextTr: string | null;
  altTextEn: string | null;
  sortOrder: number;
  isPrimary: boolean;
  productVariantId: string | null;
}

export interface AdminProductDetailDto {
  id: string;
  categoryId: string;
  productType: ProductType | "Unique" | "Multiple";
  preOrderEnabled: boolean;
  estimatedProductionDays: number | null;
  basePrice: number;
  currency: string;
  sortOrder: number;
  isActive: boolean;
  stockOnHand: number;
  stockReserved: number;
  translations: TranslationInputDto[];
  tagIds: string[];
  collectionIds: string[];
  variants: ProductVariantDto[];
  images: AdminProductImageDto[];
}

export interface UpsertProductRequest {
  categoryId: string;
  productType: number;
  preOrderEnabled: boolean;
  estimatedProductionDays: number | null;
  basePrice: number;
  currency: string;
  sortOrder: number;
  isActive: boolean;
  initialStockOnHand: number;
  translations: TranslationInputDto[];
  tagIds?: string[];
  collectionIds?: string[];
}

export interface UpsertVariantRequest {
  sku: string;
  optionName: string;
  optionValue: string;
  price: number;
  currency: string;
  isActive: boolean;
  sortOrder: number;
  initialStockOnHand?: number | null;
}

export interface AdminCategoryDto {
  id: string;
  parentCategoryId: string | null;
  imageStorageKey: string | null;
  sortOrder: number;
  isActive: boolean;
  productCount: number;
  translations: TranslationInputDto[];
}

export interface UpsertCategoryRequest {
  parentCategoryId: string | null;
  imageStorageKey: string | null;
  sortOrder: number;
  isActive: boolean;
  translations: TranslationInputDto[];
}

export interface CollectionTranslationInputDto {
  locale: "tr" | "en";
  name: string;
  description?: string | null;
}

export interface AdminCollectionDto {
  id: string;
  slug: string;
  sortOrder: number;
  isActive: boolean;
  productCount: number;
  translations: CollectionTranslationInputDto[];
}

export interface UpsertCollectionRequest {
  slug: string;
  sortOrder: number;
  isActive: boolean;
  translations: CollectionTranslationInputDto[];
}

export interface TagDto {
  id: string;
  name: string;
  slug: string;
}

export interface AdminStockItemDto {
  stockItemId: string;
  productId: string;
  productVariantId: string | null;
  productNameTr: string;
  variantLabel: string | null;
  sku: string | null;
  productType: ProductType | "Unique" | "Multiple";
  quantityOnHand: number;
  quantityReserved: number;
  availableQuantity: number;
}

export interface StockMovementDto {
  id: string;
  stockItemId: string;
  movementType: string;
  quantity: number;
  referenceType: string | null;
  note: string | null;
  actorId: string | null;
  createdAt: string;
}

async function getCsrf(): Promise<string> {
  const res = await fetch("/api/v1/auth/csrf", {
    method: "GET",
    credentials: "include",
    cache: "no-store",
  });
  if (!res.ok) throw new ApiError(res.status, "CSRF belirteci alınamadı.");
  const data = (await res.json()) as { token: string };
  return data.token;
}

async function parseError(res: Response): Promise<never> {
  let message = "İşlem başarısız oldu.";
  let code: string | undefined;
  try {
    const err = (await res.json()) as {
      detail?: string;
      title?: string;
      code?: string;
      errors?: Record<string, string[]>;
    };
    if (err.errors) {
      const first = Object.values(err.errors).flat()[0];
      if (first) message = first;
    } else {
      message = err.detail || err.title || message;
    }
    code = err.code;
  } catch {
    // ignore json parse failure
  }
  throw new ApiError(res.status, message, code);
}

async function requestJson<T>(url: string, init: RequestInit = {}): Promise<T> {
  const method = (init.method ?? "GET").toUpperCase();
  const headers = new Headers(init.headers);

  if (method !== "GET" && method !== "HEAD") {
    const csrf = await getCsrf();
    headers.set("X-XSRF-TOKEN", csrf);
    if (!(init.body instanceof FormData) && !headers.has("Content-Type")) {
      headers.set("Content-Type", "application/json");
    }
  }

  const res = await fetch(url, {
    ...init,
    method,
    credentials: "include",
    headers,
    cache: "no-store",
  });

  if (!res.ok) await parseError(res);
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

function toQuery(params: Record<string, string | number | boolean | undefined | null>): string {
  const sp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== null && v !== "") {
      sp.set(k, String(v));
    }
  }
  const str = sp.toString();
  return str ? `?${str}` : "";
}

export const adminApi = {
  getDashboard: () => requestJson<AdminDashboardDto>("/api/v1/admin/dashboard"),

  getProducts: (params: {
    search?: string;
    categoryId?: string;
    productType?: string;
    isActive?: string;
    sortBy?: string;
    sortDir?: string;
    page?: number;
    pageSize?: number;
  }) => requestJson<PagedResult<AdminProductListItemDto>>(`/api/v1/admin/products${toQuery(params)}`),

  getProduct: (id: string) => requestJson<AdminProductDetailDto>(`/api/v1/admin/products/${id}`),

  createProduct: (data: UpsertProductRequest) =>
    requestJson<{ id: string }>("/api/v1/admin/products", {
      method: "POST",
      body: JSON.stringify(data),
    }),

  updateProduct: (id: string, data: UpsertProductRequest) =>
    requestJson<void>(`/api/v1/admin/products/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),

  deleteProduct: (id: string) =>
    requestJson<void>(`/api/v1/admin/products/${id}`, { method: "DELETE" }),

  createVariant: (productId: string, data: UpsertVariantRequest) =>
    requestJson<{ id: string }>(`/api/v1/admin/products/${productId}/variants`, {
      method: "POST",
      body: JSON.stringify(data),
    }),

  updateVariant: (productId: string, variantId: string, data: UpsertVariantRequest) =>
    requestJson<void>(`/api/v1/admin/products/${productId}/variants/${variantId}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),

  deleteVariant: (productId: string, variantId: string) =>
    requestJson<void>(`/api/v1/admin/products/${productId}/variants/${variantId}`, {
      method: "DELETE",
    }),

  uploadProductImage: (
    productId: string,
    file: File,
    meta: { altTextTr?: string; altTextEn?: string; sortOrder?: number; isPrimary?: boolean; productVariantId?: string | null }
  ) => {
    const fd = new FormData();
    fd.append("file", file);
    if (meta.altTextTr) fd.append("altTextTr", meta.altTextTr);
    if (meta.altTextEn) fd.append("altTextEn", meta.altTextEn);
    fd.append("sortOrder", String(meta.sortOrder ?? 0));
    fd.append("isPrimary", String(meta.isPrimary ?? false));
    if (meta.productVariantId) fd.append("productVariantId", meta.productVariantId);
    return requestJson<AdminProductImageDto>(`/api/v1/admin/products/${productId}/images`, {
      method: "POST",
      body: fd,
    });
  },

  updateProductImage: (
    productId: string,
    imageId: string,
    data: { altTextTr: string | null; altTextEn: string | null; sortOrder: number; isPrimary: boolean; productVariantId: string | null }
  ) =>
    requestJson<AdminProductImageDto>(`/api/v1/admin/products/${productId}/images/${imageId}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),

  reorderProductImages: (productId: string, imageIds: string[]) =>
    requestJson<void>(`/api/v1/admin/products/${productId}/images/reorder`, {
      method: "PUT",
      body: JSON.stringify({ imageIds }),
    }),

  deleteProductImage: (productId: string, imageId: string) =>
    requestJson<void>(`/api/v1/admin/products/${productId}/images/${imageId}`, {
      method: "DELETE",
    }),

  getStock: (params: { search?: string; lowStockOnly?: boolean; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminStockItemDto>>(`/api/v1/admin/stock${toQuery(params)}`),

  getStockMovements: (params: { productId?: string; productVariantId?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<StockMovementDto>>(`/api/v1/admin/stock/movements${toQuery(params)}`),

  adjustStock: (data: { productId: string; productVariantId: string | null; quantityDelta: number; note: string }) =>
    requestJson<void>("/api/v1/admin/stock", {
      method: "PUT",
      body: JSON.stringify(data),
    }),

  getCategories: (params: { search?: string; isActive?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminCategoryDto>>(`/api/v1/admin/categories${toQuery(params)}`),

  getCategory: (id: string) => requestJson<AdminCategoryDto>(`/api/v1/admin/categories/${id}`),

  createCategory: (data: UpsertCategoryRequest) =>
    requestJson<{ id: string }>("/api/v1/admin/categories", {
      method: "POST",
      body: JSON.stringify(data),
    }),

  updateCategory: (id: string, data: UpsertCategoryRequest) =>
    requestJson<void>(`/api/v1/admin/categories/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),

  deleteCategory: (id: string) =>
    requestJson<void>(`/api/v1/admin/categories/${id}`, { method: "DELETE" }),

  getCollections: (params: { search?: string; isActive?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminCollectionDto>>(`/api/v1/admin/collections${toQuery(params)}`),

  getCollection: (id: string) => requestJson<AdminCollectionDto>(`/api/v1/admin/collections/${id}`),

  createCollection: (data: UpsertCollectionRequest) =>
    requestJson<{ id: string }>("/api/v1/admin/collections", {
      method: "POST",
      body: JSON.stringify(data),
    }),

  updateCollection: (id: string, data: UpsertCollectionRequest) =>
    requestJson<void>(`/api/v1/admin/collections/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),

  deleteCollection: (id: string) =>
    requestJson<void>(`/api/v1/admin/collections/${id}`, { method: "DELETE" }),

  getTags: () => requestJson<TagDto[]>("/api/v1/admin/tags"),

  // --- Orders ---
  getOrders: (params: { status?: string; from?: string; to?: string; search?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminOrderListItemDto>>(`/api/v1/admin/orders${toQuery(params)}`),

  getOrder: (id: string) => requestJson<AdminOrderDetailDto>(`/api/v1/admin/orders/${id}`),

  changeOrderStatus: (id: string, data: { newStatus: string | number; note?: string }) =>
    requestJson<AdminOrderDetailDto>(`/api/v1/admin/orders/${id}/status`, {
      method: "POST",
      body: JSON.stringify(data),
    }),

  upsertShipment: (
    id: string,
    data: { carrierName: string; trackingNumber: string; trackingUrl?: string; markShipped: boolean }
  ) =>
    requestJson<AdminOrderDetailDto>(`/api/v1/admin/orders/${id}/shipment`, {
      method: "POST",
      body: JSON.stringify(data),
    }),

  addOrderNote: (id: string, note: string) =>
    requestJson<AdminOrderDetailDto>(`/api/v1/admin/orders/${id}/notes`, {
      method: "POST",
      body: JSON.stringify({ note }),
    }),

  // --- Payments & Refunds ---
  getPayments: (params: { status?: string; search?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminPaymentListItemDto>>(`/api/v1/admin/payments${toQuery(params)}`),

  getPaymentEvents: (paymentId: string) =>
    requestJson<AdminPaymentEventDto[]>(`/api/v1/admin/payments/${paymentId}/events`),

  getRefunds: (params: { status?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminRefundListItemDto>>(`/api/v1/admin/payments/refunds${toQuery(params)}`),

  approveRefund: (refundId: string) =>
    requestJson<AdminRefundActionResultDto>(`/api/v1/admin/payments/refunds/${refundId}/approve`, {
      method: "POST",
      body: JSON.stringify({}),
    }),

  // --- Custom Orders ---
  getCustomOrders: (params: { status?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedCustomOrderListDto>(`/api/v1/admin/custom-orders${toQuery(params)}`),

  getCustomOrder: (id: string) =>
    requestJson<AdminCustomOrderDetailDto>(`/api/v1/admin/custom-orders/${id}`),

  changeCustomOrderStatus: (id: string, data: { newStatus: string | number; note?: string }) =>
    requestJson<AdminCustomOrderDetailDto>(`/api/v1/admin/custom-orders/${id}/status`, {
      method: "POST",
      body: JSON.stringify({ ...data, locale: "tr" }),
    }),

  createCustomOrderQuote: (
    id: string,
    data: { amount: number; estimatedProductionDays: number; validUntil: string; note?: string }
  ) =>
    requestJson<AdminCustomOrderDetailDto>(`/api/v1/admin/custom-orders/${id}/quotes`, {
      method: "POST",
      body: JSON.stringify({ ...data, locale: "tr" }),
    }),

  reviseCustomOrderQuote: (
    id: string,
    data: { amount: number; estimatedProductionDays: number; validUntil: string; note?: string }
  ) =>
    requestJson<AdminCustomOrderDetailDto>(`/api/v1/admin/custom-orders/${id}/quotes/revise`, {
      method: "PUT",
      body: JSON.stringify({ ...data, locale: "tr" }),
    }),

  addCustomOrderNote: (id: string, note: string) =>
    requestJson<AdminCustomOrderDetailDto>(`/api/v1/admin/custom-orders/${id}/notes`, {
      method: "POST",
      body: JSON.stringify({ note }),
    }),

  // --- Bookings, Services, Locations, Sessions ---
  getLocations: () => requestJson<AdminLocationDto[]>("/api/v1/admin/locations"),
  createLocation: (data: UpsertLocationRequest) =>
    requestJson<AdminLocationDto>("/api/v1/admin/locations", {
      method: "POST",
      body: JSON.stringify(data),
    }),
  updateLocation: (id: string, data: UpsertLocationRequest) =>
    requestJson<AdminLocationDto>(`/api/v1/admin/locations/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),
  deleteLocation: (id: string) =>
    requestJson<void>(`/api/v1/admin/locations/${id}`, { method: "DELETE" }),

  getServices: () => requestJson<AdminServiceDetailDto[]>("/api/v1/admin/services"),
  createService: (data: UpsertServiceRequest) =>
    requestJson<AdminServiceDetailDto>("/api/v1/admin/services", {
      method: "POST",
      body: JSON.stringify(data),
    }),
  updateService: (id: string, data: UpsertServiceRequest) =>
    requestJson<AdminServiceDetailDto>(`/api/v1/admin/services/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),
  deleteService: (id: string) =>
    requestJson<void>(`/api/v1/admin/services/${id}`, { method: "DELETE" }),

  createAvailabilityRule: (data: CreateAvailabilityRuleRequest) =>
    requestJson<AvailabilityRuleDto>("/api/v1/admin/availability-rules", {
      method: "POST",
      body: JSON.stringify(data),
    }),
  deleteAvailabilityRule: (id: string) =>
    requestJson<void>(`/api/v1/admin/availability-rules/${id}`, { method: "DELETE" }),

  createAvailabilityException: (data: CreateAvailabilityExceptionRequest) =>
    requestJson<AvailabilityExceptionDto>("/api/v1/admin/availability-exceptions", {
      method: "POST",
      body: JSON.stringify(data),
    }),
  deleteAvailabilityException: (id: string) =>
    requestJson<void>(`/api/v1/admin/availability-exceptions/${id}`, { method: "DELETE" }),

  getSessions: (params: { serviceId?: string; from?: string; to?: string }) =>
    requestJson<AdminSessionDto[]>(`/api/v1/admin/sessions${toQuery(params)}`),
  getSessionBookings: (sessionId: string) =>
    requestJson<AdminBookingDto[]>(`/api/v1/admin/sessions/${sessionId}/bookings`),
  createCustomSession: (data: CreateCustomSessionRequest) =>
    requestJson<AdminSessionDto>("/api/v1/admin/sessions", {
      method: "POST",
      body: JSON.stringify(data),
    }),
  generateSessions: () =>
    requestJson<{ created: number }>("/api/v1/admin/sessions/generate", {
      method: "POST",
      body: JSON.stringify({}),
    }),
  cancelSession: (id: string, reason?: string) =>
    requestJson<void>(`/api/v1/admin/sessions/${id}/cancel`, {
      method: "POST",
      body: JSON.stringify({ reason, locale: "tr" }),
    }),

  getBookings: (params: { status?: string; serviceId?: string; from?: string; to?: string }) =>
    requestJson<AdminBookingDto[]>(`/api/v1/admin/bookings${toQuery(params)}`),
  approveBooking: (id: string) =>
    requestJson<AdminBookingDto>(`/api/v1/admin/bookings/${id}/approve`, {
      method: "POST",
      body: JSON.stringify({ locale: "tr" }),
    }),
  rejectBooking: (id: string, reason?: string) =>
    requestJson<AdminBookingDto>(`/api/v1/admin/bookings/${id}/reject`, {
      method: "POST",
      body: JSON.stringify({ reason, locale: "tr" }),
    }),
  cancelBooking: (id: string, reason?: string) =>
    requestJson<AdminBookingDto>(`/api/v1/admin/bookings/${id}/cancel`, {
      method: "POST",
      body: JSON.stringify({ reason, locale: "tr" }),
    }),
  markBookingNoShow: (id: string) =>
    requestJson<AdminBookingDto>(`/api/v1/admin/bookings/${id}/no-show`, {
      method: "POST",
      body: JSON.stringify({}),
    }),
  markBookingCompleted: (id: string) =>
    requestJson<AdminBookingDto>(`/api/v1/admin/bookings/${id}/complete`, {
      method: "POST",
      body: JSON.stringify({}),
    }),
  addBookingNote: (id: string, note: string) =>
    requestJson<AdminBookingDto>(`/api/v1/admin/bookings/${id}/notes`, {
      method: "POST",
      body: JSON.stringify({ note }),
    }),

  // --- Reviews ---
  getReviews: (params: { status?: string; search?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminReviewDto>>(`/api/v1/admin/reviews${toQuery(params)}`),
  approveReview: (id: string) =>
    requestJson<void>(`/api/v1/admin/reviews/${id}/approve`, { method: "POST", body: JSON.stringify({}) }),
  rejectReview: (id: string, reason?: string) =>
    requestJson<void>(`/api/v1/admin/reviews/${id}/reject`, {
      method: "POST",
      body: JSON.stringify({ reason }),
    }),
  deleteReview: (id: string) =>
    requestJson<void>(`/api/v1/admin/reviews/${id}`, { method: "DELETE" }),

  // --- Content ---
  getPages: () => requestJson<AdminPageDto[]>("/api/v1/admin/content/pages"),
  createPage: (data: UpsertPageRequest) =>
    requestJson<AdminPageDto>("/api/v1/admin/content/pages", {
      method: "POST",
      body: JSON.stringify(data),
    }),
  updatePage: (id: string, data: UpsertPageRequest) =>
    requestJson<void>(`/api/v1/admin/content/pages/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),
  deletePage: (id: string) =>
    requestJson<void>(`/api/v1/admin/content/pages/${id}`, { method: "DELETE" }),

  getBlogPosts: (params: { page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminBlogPostDto>>(`/api/v1/admin/content/blog${toQuery(params)}`),
  createBlogPost: (data: UpsertBlogPostRequest) =>
    requestJson<{ id: string }>("/api/v1/admin/content/blog", {
      method: "POST",
      body: JSON.stringify(data),
    }),
  updateBlogPost: (id: string, data: UpsertBlogPostRequest) =>
    requestJson<void>(`/api/v1/admin/content/blog/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),
  uploadBlogCover: (id: string, file: File) => {
    const fd = new FormData();
    fd.append("file", file);
    return requestJson<{ coverUrl: string }>(`/api/v1/admin/content/blog/${id}/cover`, {
      method: "POST",
      body: fd,
    });
  },
  deleteBlogPost: (id: string) =>
    requestJson<void>(`/api/v1/admin/content/blog/${id}`, { method: "DELETE" }),

  getGallery: () => requestJson<AdminGalleryItemDto[]>("/api/v1/admin/content/gallery"),
  createGalleryItem: (file: File, meta: { titleTr: string; titleEn?: string; captionTr?: string; sortOrder: number; isPublished: boolean }) => {
    const fd = new FormData();
    fd.append("file", file);
    fd.append("titleTr", meta.titleTr);
    if (meta.titleEn) fd.append("titleEn", meta.titleEn);
    if (meta.captionTr) fd.append("captionTr", meta.captionTr);
    fd.append("sortOrder", String(meta.sortOrder));
    fd.append("isPublished", String(meta.isPublished));
    return requestJson<AdminGalleryItemDto>("/api/v1/admin/content/gallery", {
      method: "POST",
      body: fd,
    });
  },
  updateGalleryItem: (id: string, data: { sortOrder: number; isPublished: boolean; translations: { locale: string; title: string; caption?: string | null }[] }) =>
    requestJson<void>(`/api/v1/admin/content/gallery/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),
  deleteGalleryItem: (id: string) =>
    requestJson<void>(`/api/v1/admin/content/gallery/${id}`, { method: "DELETE" }),

  // --- Users (Admin) ---
  getUsers: (params: { search?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminUserListItemDto>>(`/api/v1/admin/users${toQuery(params)}`),
  updateUserRoles: (id: string, roles: string[]) =>
    requestJson<void>(`/api/v1/admin/users/${id}/roles`, {
      method: "POST",
      body: JSON.stringify({ roles }),
    }),
  lockUser: (id: string) =>
    requestJson<void>(`/api/v1/admin/users/${id}/lock`, { method: "POST", body: JSON.stringify({}) }),
  unlockUser: (id: string) =>
    requestJson<void>(`/api/v1/admin/users/${id}/unlock`, { method: "POST", body: JSON.stringify({}) }),
  anonymizeUser: (id: string, password: string) =>
    requestJson<void>(`/api/v1/admin/users/${id}/anonymize-verified`, {
      method: "POST",
      body: JSON.stringify({ password }),
    }),

  // --- Audit ---
  getAuditLogs: (params: { actorEmail?: string; entityType?: string; action?: string; from?: string; to?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminAuditLogDto>>(`/api/v1/admin/audit-logs${toQuery(params)}`),

  // --- Settings (Admin) ---
  getSettings: () => requestJson<SiteSettingDto[]>("/api/v1/admin/settings"),
  updateSettings: (settings: SiteSettingDto[]) =>
    requestJson<SiteSettingDto[]>("/api/v1/admin/settings", {
      method: "PUT",
      body: JSON.stringify({ settings }),
    }),

  // --- Reports ---
  getSalesReport: (params: { from?: string; to?: string }) =>
    requestJson<SalesReportDto>(`/api/v1/admin/reports/sales${toQuery(params)}`),

  // --- Discounts ---
  getDiscounts: (params: { search?: string; page?: number; pageSize?: number }) =>
    requestJson<PagedResult<AdminDiscountDto>>(`/api/v1/admin/discounts${toQuery(params)}`),
  createDiscount: (data: UpsertDiscountRequest) =>
    requestJson<{ id: string }>("/api/v1/admin/discounts", {
      method: "POST",
      body: JSON.stringify(data),
    }),
  updateDiscount: (id: string, data: UpsertDiscountRequest) =>
    requestJson<void>(`/api/v1/admin/discounts/${id}`, {
      method: "PUT",
      body: JSON.stringify(data),
    }),
  deleteDiscount: (id: string) =>
    requestJson<void>(`/api/v1/admin/discounts/${id}`, { method: "DELETE" }),
};

// --- 7b Types ---

export interface AdminOrderListItemDto {
  id: string;
  orderNumber: string;
  status: string | number;
  customerName: string;
  contactEmail: string;
  totalAmount: number;
  currency: string;
  itemCount: number;
  createdAt: string;
}

export interface AdminOrderAddressDto {
  firstName: string;
  lastName: string;
  phone: string;
  addressLine1: string;
  addressLine2?: string | null;
  city: string;
  district: string;
  postalCode?: string | null;
}

export interface AdminOrderItemDto {
  id: string;
  productName: string;
  variantName?: string | null;
  imageUrl?: string | null;
  unitPrice: number;
  quantity: number;
  totalPrice: number;
  currency: string;
}

export interface AdminOrderStatusHistoryDto {
  id: string;
  fromStatus: string | number;
  toStatus: string | number;
  note?: string | null;
  actorId?: string | null;
  createdAt: string;
}

export interface AdminShipmentDto {
  id: string;
  carrierName: string;
  trackingNumber: string;
  trackingUrl?: string | null;
  status: string | number;
  shippedAt?: string | null;
  deliveredAt?: string | null;
}

export interface AdminOrderDetailDto {
  id: string;
  orderNumber: string;
  status: string | number;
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
  shippingAddress: AdminOrderAddressDto;
  billingAddress: AdminOrderAddressDto;
  items: AdminOrderItemDto[];
  statusHistory: AdminOrderStatusHistoryDto[];
  shipments: AdminShipmentDto[];
  payments: AdminPaymentListItemDto[];
  createdAt: string;
}

export interface AdminPaymentListItemDto {
  id: string;
  orderId?: string | null;
  orderNumber?: string | null;
  bookingId?: string | null;
  bookingReferenceCode?: string | null;
  amount: number;
  currency: string;
  status: string | number;
  provider: string;
  iyzicoPaymentId?: string | null;
  conversationId: string;
  failureReason?: string | null;
  paidAt?: string | null;
  createdAt: string;
}

export interface AdminPaymentEventDto {
  id: string;
  eventType: string;
  rawPayload: string;
  remoteIp?: string | null;
  receivedAt: string;
  processedAt?: string | null;
}

export interface AdminRefundListItemDto {
  id: string;
  paymentId: string;
  paymentAmount: number;
  refundAmount: number;
  currency: string;
  status: string | number;
  iyzicoRefundReference?: string | null;
  reason?: string | null;
  targetType: string;
  referenceNumber?: string | null;
  customerEmail?: string | null;
  createdAt: string;
}

export interface AdminRefundActionResultDto {
  refundId: string;
  paymentId: string;
  status: string | number;
  paymentStatus: string | number;
  amount: number;
  iyzicoRefundReference?: string | null;
}

export interface AdminCustomOrderSummaryDto {
  id: string;
  requestNumber: string;
  status: string | number;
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

export interface PagedCustomOrderListDto {
  items: AdminCustomOrderSummaryDto[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface AdminCustomOrderDetailDto {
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
  adminNote?: string | null;
  status: string | number;
  linkedOrderId?: string | null;
  linkedOrderNumber?: string | null;
  attachments: {
    id: string;
    originalFileName: string;
    contentType: string;
    fileSizeBytes: number;
    createdAt: string;
  }[];
  quotes: {
    id: string;
    quoteNumber: string;
    amount: number;
    currency: string;
    estimatedProductionDays: number;
    validUntil: string;
    note?: string | null;
    status: string | number;
    createdAt: string;
  }[];
  statusHistory: {
    id: string;
    fromStatus: string | number;
    toStatus: string | number;
    note?: string | null;
    actorId?: string | null;
    createdAt: string;
  }[];
  createdAt: string;
  updatedAt?: string | null;
}

// --- 7c Types ---

export interface AdminLocationDto {
  id: string;
  name: string;
  address: string;
  city: string;
  isActive: boolean;
}

export interface UpsertLocationRequest {
  name: string;
  address: string;
  city: string;
  isActive: boolean;
}

export interface AvailabilityRuleDto {
  id: string;
  serviceId: string;
  dayOfWeek: number | string;
  startTime: string;
  endTime: string;
  isActive: boolean;
}

export interface AvailabilityExceptionDto {
  id: string;
  serviceId: string;
  exceptionDate: string;
  isBlocked: boolean;
  startTime?: string | null;
  endTime?: string | null;
  note?: string | null;
}

export interface AdminServiceDetailDto {
  id: string;
  locationId?: string | null;
  paymentMode: number | string;
  depositType?: number | string | null;
  depositAmount?: number | null;
  price: number;
  currency: string;
  requiresApproval: boolean;
  cancellationHours: number;
  defaultCapacity: number;
  durationMinutes: number;
  isActive: boolean;
  sortOrder: number;
  translations: TranslationInputDto[];
  availabilityRules: AvailabilityRuleDto[];
  availabilityExceptions: AvailabilityExceptionDto[];
}

export interface UpsertServiceRequest {
  locationId: string | null;
  paymentMode: number;
  depositType: number | null;
  depositAmount: number | null;
  price: number;
  requiresApproval: boolean;
  cancellationHours: number;
  defaultCapacity: number;
  durationMinutes: number;
  isActive: boolean;
  sortOrder: number;
  translations: TranslationInputDto[];
}

export interface CreateAvailabilityRuleRequest {
  serviceId: string;
  dayOfWeek: number;
  startTime: string;
  endTime: string;
  isActive: boolean;
}

export interface CreateAvailabilityExceptionRequest {
  serviceId: string;
  exceptionDate: string;
  isBlocked: boolean;
  startTime?: string | null;
  endTime?: string | null;
  note?: string | null;
}

export interface AdminSessionDto {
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

export interface CreateCustomSessionRequest {
  serviceId: string;
  locationId: string | null;
  startsAt: string;
  endsAt: string;
  capacity: number | null;
}

export interface AdminBookingDto {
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
  paymentModeSnapshot: number | string;
  status: number | string;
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

// --- 7d Types ---

export interface AdminReviewDto {
  id: string;
  productId: string;
  productNameTr: string;
  userId: string;
  rating: number;
  title?: string | null;
  body: string;
  displayName: string;
  status: number | string;
  rejectionReason?: string | null;
  createdAt: string;
}

export interface PageTranslationInput {
  locale: "tr" | "en";
  title: string;
  body: string;
  metaTitle?: string | null;
  metaDescription?: string | null;
}

export interface UpsertPageRequest {
  slug: string;
  isPublished: boolean;
  translations: PageTranslationInput[];
}

export interface AdminPageDto {
  id: string;
  slug: string;
  isPublished: boolean;
  publishedAt?: string | null;
  translations: PageTranslationInput[];
}

export interface BlogPostTranslationInput {
  locale: "tr" | "en";
  title: string;
  slug: string;
  excerpt?: string | null;
  body: string;
  metaTitle?: string | null;
  metaDescription?: string | null;
}

export interface UpsertBlogPostRequest {
  isPublished: boolean;
  publishedAt?: string | null;
  translations: BlogPostTranslationInput[];
}

export interface AdminBlogPostDto {
  id: string;
  coverUrl?: string | null;
  isPublished: boolean;
  publishedAt?: string | null;
  translations: BlogPostTranslationInput[];
}

export interface AdminGalleryItemDto {
  id: string;
  imageUrl: string;
  sortOrder: number;
  isPublished: boolean;
  translations: { locale: string; title: string; caption?: string | null }[];
}

export interface AdminUserListItemDto {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  roles: string[];
  emailConfirmed: boolean;
  twoFactorEnabled: boolean;
  lockoutEnd?: string | null;
  isDeleted: boolean;
  createdAt: string;
}

export interface AdminAuditLogDto {
  id: string;
  actorId?: string | null;
  actorEmail?: string | null;
  action: string;
  entityType: string;
  entityId: string;
  oldValues?: string | null;
  newValues?: string | null;
  ipAddress?: string | null;
  createdAt: string;
}

export interface SiteSettingDto {
  key: string;
  value: string;
  description?: string | null;
}

export interface SalesReportDto {
  from: string;
  to: string;
  orderCount: number;
  totalRevenue: number;
  topProducts: { productId?: string | null; productName: string; quantitySold: number; revenue: number }[];
  paymentStatusBreakdown: { status: string; count: number; amount: number }[];
  totalSessionCapacity: number;
  totalSessionBooked: number;
  bookingOccupancyRate: number;
}

export interface AdminDiscountDto {
  id: string;
  code: string;
  discountType: number | string;
  value: number;
  currency: string;
  minOrderAmount?: number | null;
  maxUsageCount?: number | null;
  usageCount: number;
  validFrom?: string | null;
  validUntil?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface UpsertDiscountRequest {
  code: string;
  discountType: number;
  value: number;
  minOrderAmount?: number | null;
  maxUsageCount?: number | null;
  validFrom?: string | null;
  validUntil?: string | null;
  isActive: boolean;
}
