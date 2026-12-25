export interface CategoryDto {
  id: string;
  parentCategoryId?: string | null;
  name: string;
  slug: string;
  description?: string | null;
  metaTitle?: string | null;
  metaDescription?: string | null;
  imageUrl?: string | null;
  sortOrder: number;
}

export interface ProductImageDto {
  id: string;
  storageKey: string;
  url400: string;
  url800: string;
  url1600: string;
  width: number;
  height: number;
  altText?: string | null;
  sortOrder: number;
  isPrimary: boolean;
  productVariantId?: string | null;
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

export type ProductType = "unique" | "multiple";

export interface ProductListItemDto {
  id: string;
  name: string;
  slug: string;
  productType: ProductType;
  preOrderEnabled: boolean;
  estimatedProductionDays?: number | null;
  basePrice: number;
  currency: string;
  availableStock: number;
  categoryName: string;
  categorySlug: string;
  primaryImage?: ProductImageDto | null;
}

export interface ProductDetailDto {
  id: string;
  categoryId: string;
  categoryName: string;
  categorySlug: string;
  name: string;
  slug: string;
  description?: string | null;
  metaTitle?: string | null;
  metaDescription?: string | null;
  productType: ProductType;
  preOrderEnabled: boolean;
  estimatedProductionDays?: number | null;
  basePrice: number;
  currency: string;
  availableStock: number;
  images: ProductImageDto[];
  variants: ProductVariantDto[];
  tags: string[];
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export const BLUR_PLACEHOLDER_DATA_URL =
  "data:image/svg+xml;base64,PHN2ZyB3aWR0aD0iNDAiIGhlaWdodD0iNTAiIHhtbG5zPSJodHRwOi8vd3d3LnczLm9yZy8yMDAwL3N2ZyI+PHJlY3Qgd2lkdGg9IjEwMCUiIGhlaWdodD0iMTAwJSIgZmlsbD0iI2RjZWJlNiIvPjwvc3ZnPg==";

const API_BASE = process.env.API_INTERNAL_URL ?? "http://localhost:5080";

export async function fetchCategories(locale: string): Promise<CategoryDto[]> {
  try {
    const res = await fetch(`${API_BASE}/api/v1/categories?locale=${encodeURIComponent(locale)}`, {
      next: { revalidate: 120 },
    });
    if (!res.ok) return [];
    return (await res.json()) as CategoryDto[];
  } catch {
    return [];
  }
}

export async function fetchProducts(params: {
  locale: string;
  categorySlug?: string;
  search?: string;
  minPrice?: number;
  maxPrice?: number;
  inStockOnly?: boolean;
  sort?: string;
  page?: number;
  pageSize?: number;
}): Promise<PagedResult<ProductListItemDto>> {
  const empty: PagedResult<ProductListItemDto> = {
    items: [],
    totalCount: 0,
    page: params.page ?? 1,
    pageSize: params.pageSize ?? 12,
    totalPages: 0,
  };

  try {
    const qs = new URLSearchParams({
      locale: params.locale,
      page: String(params.page ?? 1),
      pageSize: String(params.pageSize ?? 12),
    });
    if (params.categorySlug) qs.set("categorySlug", params.categorySlug);
    if (params.search) qs.set("search", params.search);
    if (params.minPrice !== undefined) qs.set("minPrice", String(params.minPrice));
    if (params.maxPrice !== undefined) qs.set("maxPrice", String(params.maxPrice));
    if (params.inStockOnly) qs.set("inStockOnly", "true");
    if (params.sort) qs.set("sort", params.sort);

    const res = await fetch(`${API_BASE}/api/v1/products?${qs.toString()}`, {
      next: { revalidate: 60 },
    });
    if (!res.ok) return empty;
    return (await res.json()) as PagedResult<ProductListItemDto>;
  } catch {
    return empty;
  }
}

export async function fetchProductBySlug(
  slug: string,
  locale: string
): Promise<ProductDetailDto | null> {
  try {
    const res = await fetch(
      `${API_BASE}/api/v1/products/${encodeURIComponent(slug)}?locale=${encodeURIComponent(locale)}`,
      { next: { revalidate: 60 } }
    );
    if (!res.ok) return null;
    return (await res.json()) as ProductDetailDto;
  } catch {
    return null;
  }
}

export interface ProductRecommendationsDto {
  similarProducts: ProductListItemDto[];
  alsoBoughtProducts: ProductListItemDto[];
}

export async function fetchProductRecommendations(
  productId: string,
  locale: string
): Promise<ProductRecommendationsDto> {
  try {
    const res = await fetch(
      `${API_BASE}/api/v1/products/${encodeURIComponent(productId)}/recommendations?locale=${encodeURIComponent(locale)}`,
      { next: { revalidate: 60 } }
    );
    if (!res.ok) return { similarProducts: [], alsoBoughtProducts: [] };
    return (await res.json()) as ProductRecommendationsDto;
  } catch {
    return { similarProducts: [], alsoBoughtProducts: [] };
  }
}

export function formatPrice(amount: number, locale: string): string {
  return new Intl.NumberFormat(locale === "en" ? "en-US" : "tr-TR", {
    style: "currency",
    currency: "TRY",
    minimumFractionDigits: 0,
    maximumFractionDigits: 2,
  }).format(amount);
}
