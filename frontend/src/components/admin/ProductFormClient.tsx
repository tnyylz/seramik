"use client";

import React, { useCallback, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { Link } from "@/i18n/routing";
import {
  adminApi,
  type AdminCategoryDto,
  type AdminCollectionDto,
  type AdminProductDetailDto,
  type AdminProductImageDto,
  type ProductVariantDto,
  type TagDto,
  type TranslationInputDto,
} from "@/lib/admin-api";
import { CheckboxField, Field, SelectInput, TextAreaInput, TextInput } from "./FormFields";
import { ConfirmDialog } from "./ConfirmDialog";
import { useToast } from "./ToastProvider";

function slugify(val: string): string {
  return val
    .toLowerCase()
    .replace(/ğ/g, "g")
    .replace(/ü/g, "u")
    .replace(/ş/g, "s")
    .replace(/ı/g, "i")
    .replace(/ö/g, "o")
    .replace(/ç/g, "c")
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "");
}

const emptyTranslation = (locale: "tr" | "en"): TranslationInputDto => ({
  locale,
  name: "",
  slug: "",
  description: "",
  metaTitle: "",
  metaDescription: "",
});

export function ProductFormClient({ productId }: { productId?: string }) {
  const router = useRouter();
  const { notify } = useToast();
  const isEdit = Boolean(productId);

  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [localeTab, setLocaleTab] = useState<"tr" | "en">("tr");

  const [categories, setCategories] = useState<AdminCategoryDto[]>([]);
  const [collections, setCollections] = useState<AdminCollectionDto[]>([]);
  const [tags, setTags] = useState<TagDto[]>([]);

  const [categoryId, setCategoryId] = useState("");
  const [productType, setProductType] = useState<number>(1);
  const [preOrderEnabled, setPreOrderEnabled] = useState(false);
  const [estimatedProductionDays, setEstimatedProductionDays] = useState<string>("");
  const [basePrice, setBasePrice] = useState<string>("0");
  const [sortOrder, setSortOrder] = useState<string>("0");
  const [isActive, setIsActive] = useState(true);
  const [initialStockOnHand, setInitialStockOnHand] = useState<string>("1");
  const [stockReserved, setStockReserved] = useState<number>(0);

  const [trTrans, setTrTrans] = useState<TranslationInputDto>(emptyTranslation("tr"));
  const [enTrans, setEnTrans] = useState<TranslationInputDto>(emptyTranslation("en"));
  const [selectedTagIds, setSelectedTagIds] = useState<string[]>([]);
  const [selectedCollectionIds, setSelectedCollectionIds] = useState<string[]>([]);

  const [variants, setVariants] = useState<ProductVariantDto[]>([]);
  const [images, setImages] = useState<AdminProductImageDto[]>([]);

  // Variant form state
  const [vSku, setVSku] = useState("");
  const [vOptionName, setVOptionName] = useState("Renk");
  const [vOptionValue, setVOptionValue] = useState("");
  const [vPrice, setVPrice] = useState("0");
  const [vStock, setVStock] = useState("1");
  const [editingVariantId, setEditingVariantId] = useState<string | null>(null);
  const [savingVariant, setSavingVariant] = useState(false);

  // Image upload state
  const [dragOver, setDragOver] = useState(false);
  const [uploadingImage, setUploadingImage] = useState(false);
  const [confirmDeleteProduct, setConfirmDeleteProduct] = useState(false);
  const [deletingProduct, setDeletingProduct] = useState(false);

  const loadProduct = useCallback(async () => {
    if (!productId) return;
    const p: AdminProductDetailDto = await adminApi.getProduct(productId);
    setCategoryId(p.categoryId);
    setProductType(p.productType === 0 || p.productType === "Unique" ? 0 : 1);
    setPreOrderEnabled(p.preOrderEnabled);
    setEstimatedProductionDays(p.estimatedProductionDays ? String(p.estimatedProductionDays) : "");
    setBasePrice(String(p.basePrice));
    setSortOrder(String(p.sortOrder));
    setIsActive(p.isActive);
    setInitialStockOnHand(String(p.stockOnHand));
    setStockReserved(p.stockReserved);

    const tr = p.translations.find((t) => t.locale === "tr");
    const en = p.translations.find((t) => t.locale === "en");
    setTrTrans(tr ? { ...emptyTranslation("tr"), ...tr } : emptyTranslation("tr"));
    setEnTrans(en ? { ...emptyTranslation("en"), ...en } : emptyTranslation("en"));
    setSelectedTagIds(p.tagIds);
    setSelectedCollectionIds(p.collectionIds);
    setVariants(p.variants);
    setImages(p.images);
  }, [productId]);

  useEffect(() => {
    let active = true;
    Promise.all([
      adminApi.getCategories({ page: 1, pageSize: 100 }),
      adminApi.getCollections({ page: 1, pageSize: 100 }),
      adminApi.getTags(),
    ])
      .then(async ([catRes, colRes, tagRes]) => {
        if (!active) return;
        setCategories(catRes.items);
        setCollections(colRes.items);
        setTags(tagRes);
        if (!productId && catRes.items.length > 0) {
          setCategoryId(catRes.items[0].id);
        }
        if (productId) {
          await loadProduct();
        }
      })
      .catch((err) => {
        if (active) notify(err instanceof Error ? err.message : "Veriler yüklenemedi.", "error");
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [productId, loadProduct, notify]);

  const currentTrans = localeTab === "tr" ? trTrans : enTrans;
  const setCurrentTrans = (patch: Partial<TranslationInputDto>) => {
    if (localeTab === "tr") {
      setTrTrans((prev) => ({ ...prev, ...patch }));
    } else {
      setEnTrans((prev) => ({ ...prev, ...patch }));
    }
  };

  const handleSaveProduct = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!trTrans.name.trim() || !trTrans.slug.trim()) {
      notify("Türkçe ürün adı ve slug zorunludur.", "error");
      setLocaleTab("tr");
      return;
    }

    const translations: TranslationInputDto[] = [trTrans];
    if (enTrans.name.trim() && enTrans.slug.trim()) {
      translations.push(enTrans);
    }

    setSaving(true);
    try {
      const payload = {
        categoryId,
        productType,
        preOrderEnabled,
        estimatedProductionDays: preOrderEnabled && estimatedProductionDays ? Number(estimatedProductionDays) : null,
        basePrice: Number(basePrice) || 0,
        currency: "TRY",
        sortOrder: Number(sortOrder) || 0,
        isActive,
        initialStockOnHand: Number(initialStockOnHand) || 0,
        translations,
        tagIds: selectedTagIds,
        collectionIds: selectedCollectionIds,
      };

      if (isEdit && productId) {
        await adminApi.updateProduct(productId, payload);
        notify("Ürün güncellendi.", "success");
        await loadProduct();
      } else {
        const res = await adminApi.createProduct(payload);
        notify("Ürün oluşturuldu. Şimdi görsel ve varyasyon ekleyebilirsiniz.", "success");
        router.push(`/tr/admin/urunler/${res.id}`);
      }
    } catch (err) {
      notify(err instanceof Error ? err.message : "Ürün kaydedilemedi.", "error");
    } finally {
      setSaving(false);
    }
  };

  const handleSaveVariant = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!productId) return;
    setSavingVariant(true);
    try {
      const req = {
        sku: vSku.trim(),
        optionName: vOptionName.trim(),
        optionValue: vOptionValue.trim(),
        price: Number(vPrice) || 0,
        currency: "TRY",
        isActive: true,
        sortOrder: variants.length,
        initialStockOnHand: editingVariantId ? null : Number(vStock) || 0,
      };
      if (editingVariantId) {
        await adminApi.updateVariant(productId, editingVariantId, req);
        notify("Varyasyon güncellendi.", "success");
      } else {
        await adminApi.createVariant(productId, req);
        notify("Varyasyon eklendi.", "success");
      }
      setVSku("");
      setVOptionValue("");
      setVPrice(basePrice);
      setVStock("1");
      setEditingVariantId(null);
      await loadProduct();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Varyasyon kaydedilemedi.", "error");
    } finally {
      setSavingVariant(false);
    }
  };

  const handleDeleteVariant = async (variantId: string) => {
    if (!productId) return;
    try {
      await adminApi.deleteVariant(productId, variantId);
      notify("Varyasyon silindi.", "success");
      await loadProduct();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Varyasyon silinemedi.", "error");
    }
  };

  const handleUploadFiles = async (files: FileList | null) => {
    if (!productId || !files || files.length === 0) return;
    setUploadingImage(true);
    try {
      for (let i = 0; i < files.length; i++) {
        await adminApi.uploadProductImage(productId, files[i], {
          sortOrder: images.length + i,
          isPrimary: images.length === 0 && i === 0,
        });
      }
      notify(`${files.length} görsel yüklendi.`, "success");
      await loadProduct();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Görsel yüklenemedi.", "error");
    } finally {
      setUploadingImage(false);
    }
  };

  const handleMoveImage = async (idx: number, dir: -1 | 1) => {
    if (!productId) return;
    const nextIdx = idx + dir;
    if (nextIdx < 0 || nextIdx >= images.length) return;
    const copy = [...images];
    const [moved] = copy.splice(idx, 1);
    copy.splice(nextIdx, 0, moved);
    setImages(copy);
    try {
      await adminApi.reorderProductImages(
        productId,
        copy.map((i) => i.id)
      );
      notify("Görsel sırası güncellendi.", "success");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Sıralama güncellenemedi.", "error");
      await loadProduct();
    }
  };

  const handleUpdateImageMeta = async (img: AdminProductImageDto, patch: Partial<AdminProductImageDto>) => {
    if (!productId) return;
    try {
      await adminApi.updateProductImage(productId, img.id, {
        altTextTr: patch.altTextTr !== undefined ? patch.altTextTr : img.altTextTr,
        altTextEn: patch.altTextEn !== undefined ? patch.altTextEn : img.altTextEn,
        sortOrder: patch.sortOrder ?? img.sortOrder,
        isPrimary: patch.isPrimary ?? img.isPrimary,
        productVariantId: img.productVariantId,
      });
      notify("Görsel bilgisi güncellendi.", "success");
      await loadProduct();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Görsel güncellenemedi.", "error");
    }
  };

  const handleDeleteImage = async (imageId: string) => {
    if (!productId) return;
    try {
      await adminApi.deleteProductImage(productId, imageId);
      notify("Görsel silindi.", "success");
      await loadProduct();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Görsel silinemedi.", "error");
    }
  };

  const handleDeleteProduct = async () => {
    if (!productId) return;
    setDeletingProduct(true);
    try {
      await adminApi.deleteProduct(productId);
      notify("Ürün silindi.", "success");
      router.push("/tr/admin/urunler");
    } catch (err) {
      notify(err instanceof Error ? err.message : "Ürün silinemedi.", "error");
    } finally {
      setDeletingProduct(false);
    }
  };

  if (loading) {
    return <div className="text-sm text-text-muted py-12">Ürün bilgileri yükleniyor...</div>;
  }

  return (
    <div className="space-y-8">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <Link href="/admin/urunler" className="text-xs text-secondary hover:underline">
            ← Ürünlere Dön
          </Link>
          <h1 className="font-serif text-3xl text-primary mt-1">
            {isEdit ? trTrans.name || "Ürün Düzenle" : "Yeni Ürün"}
          </h1>
        </div>
        {isEdit && (
          <button
            type="button"
            onClick={() => setConfirmDeleteProduct(true)}
            className="px-4 py-2 rounded-md border border-accent/50 text-sm text-accent-dark hover:bg-accent/10"
          >
            Ürünü Sil
          </button>
        )}
      </div>

      <form onSubmit={handleSaveProduct} className="space-y-6">
        {/* Dil Sekmeleri (TR / EN) */}
        <section className="rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-4">
          <div className="flex items-center justify-between border-b border-sage/20 pb-3">
            <h2 className="font-serif text-xl text-primary">Çeviri &amp; İçerik</h2>
            <div className="flex rounded-md border border-sage/40 overflow-hidden text-xs font-medium">
              <button
                type="button"
                onClick={() => setLocaleTab("tr")}
                className={`px-3 py-1.5 ${localeTab === "tr" ? "bg-primary text-white" : "bg-white text-text"}`}
              >
                Türkçe (TR)
              </button>
              <button
                type="button"
                onClick={() => setLocaleTab("en")}
                className={`px-3 py-1.5 ${localeTab === "en" ? "bg-primary text-white" : "bg-white text-text"}`}
              >
                İngilizce (EN)
              </button>
            </div>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <Field label={`Ürün Adı (${localeTab.toUpperCase()})`} required={localeTab === "tr"}>
              <TextInput
                value={currentTrans.name}
                onChange={(e) => {
                  const name = e.target.value;
                  setCurrentTrans({
                    name,
                    slug: currentTrans.slug ? currentTrans.slug : slugify(name),
                  });
                }}
              />
            </Field>
            <Field label={`Slug (${localeTab.toUpperCase()})`} required={localeTab === "tr"}>
              <div className="flex gap-2">
                <TextInput
                  value={currentTrans.slug}
                  onChange={(e) => setCurrentTrans({ slug: e.target.value })}
                />
                <button
                  type="button"
                  onClick={() => setCurrentTrans({ slug: slugify(currentTrans.name) })}
                  className="px-3 py-2 rounded-md border border-sage/50 text-xs text-primary hover:bg-surface shrink-0"
                >
                  Üret
                </button>
              </div>
            </Field>
          </div>

          <Field label={`Açıklama (${localeTab.toUpperCase()})`}>
            <TextAreaInput
              rows={3}
              value={currentTrans.description ?? ""}
              onChange={(e) => setCurrentTrans({ description: e.target.value })}
            />
          </Field>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <Field label="Meta Başlık">
              <TextInput
                value={currentTrans.metaTitle ?? ""}
                onChange={(e) => setCurrentTrans({ metaTitle: e.target.value })}
              />
            </Field>
            <Field label="Meta Açıklama">
              <TextInput
                value={currentTrans.metaDescription ?? ""}
                onChange={(e) => setCurrentTrans({ metaDescription: e.target.value })}
              />
            </Field>
          </div>
        </section>

        {/* Temel Bilgiler */}
        <section className="rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-4">
          <h2 className="font-serif text-xl text-primary">Fiyat, Tür &amp; İlişkiler</h2>
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
            <Field label="Kategori" required>
              <SelectInput value={categoryId} onChange={(e) => setCategoryId(e.target.value)}>
                {categories.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.translations.find((t) => t.locale === "tr")?.name ?? "-"}
                  </option>
                ))}
              </SelectInput>
            </Field>
            <Field label="Ürün Türü" required>
              <SelectInput
                value={String(productType)}
                onChange={(e) => setProductType(Number(e.target.value))}
              >
                <option value="0">Tekil (Unique - 1 adet)</option>
                <option value="1">Çoklu (Multiple)</option>
              </SelectInput>
            </Field>
            <Field label="Taban Fiyat (TRY)" required>
              <TextInput
                type="number"
                step="0.01"
                min="0"
                value={basePrice}
                onChange={(e) => setBasePrice(e.target.value)}
              />
            </Field>
            <Field label="Sıralama">
              <TextInput
                type="number"
                value={sortOrder}
                onChange={(e) => setSortOrder(e.target.value)}
              />
            </Field>
          </div>

          <div className="flex flex-wrap items-center gap-6 pt-2">
            <CheckboxField label="Aktif (Vitrinde Görünür)" checked={isActive} onChange={setIsActive} />
            <CheckboxField
              label="Ön Sipariş Açık"
              checked={preOrderEnabled}
              onChange={setPreOrderEnabled}
            />
            {preOrderEnabled && (
              <div className="w-48">
                <Field label="Tahmini Üretim Süresi (Gün)" required>
                  <TextInput
                    type="number"
                    min="1"
                    value={estimatedProductionDays}
                    onChange={(e) => setEstimatedProductionDays(e.target.value)}
                  />
                </Field>
              </div>
            )}
            {!isEdit ? (
              <div className="w-44">
                <Field label="Başlangıç Stoğu">
                  <TextInput
                    type="number"
                    min="0"
                    value={initialStockOnHand}
                    onChange={(e) => setInitialStockOnHand(e.target.value)}
                  />
                </Field>
              </div>
            ) : (
              <div className="text-xs text-text-muted">
                Temel Stok: <strong>{initialStockOnHand}</strong> (Rezerve: {stockReserved}) ·{" "}
                <Link href="/admin/stok" className="text-secondary underline">
                  Stok Düzelt
                </Link>
              </div>
            )}
          </div>

          {collections.length > 0 && (
            <div className="pt-2 space-y-2">
              <div className="text-xs font-medium text-text">Koleksiyonlar</div>
              <div className="flex flex-wrap gap-3">
                {collections.map((col) => {
                  const label = col.translations.find((t) => t.locale === "tr")?.name ?? col.slug;
                  const checked = selectedCollectionIds.includes(col.id);
                  return (
                    <CheckboxField
                      key={col.id}
                      label={label}
                      checked={checked}
                      onChange={(c) =>
                        setSelectedCollectionIds((prev) =>
                          c ? [...prev, col.id] : prev.filter((x) => x !== col.id)
                        )
                      }
                    />
                  );
                })}
              </div>
            </div>
          )}

          {tags.length > 0 && (
            <div className="pt-2 space-y-2">
              <div className="text-xs font-medium text-text">Etiketler</div>
              <div className="flex flex-wrap gap-3">
                {tags.map((tag) => {
                  const checked = selectedTagIds.includes(tag.id);
                  return (
                    <CheckboxField
                      key={tag.id}
                      label={tag.name}
                      checked={checked}
                      onChange={(c) =>
                        setSelectedTagIds((prev) =>
                          c ? [...prev, tag.id] : prev.filter((x) => x !== tag.id)
                        )
                      }
                    />
                  );
                })}
              </div>
            </div>
          )}
        </section>

        <div className="flex justify-end">
          <button
            type="submit"
            disabled={saving}
            className="px-6 py-2.5 rounded-md bg-primary text-text-on-primary text-sm font-medium hover:bg-primary-light disabled:opacity-50"
          >
            {saving ? "Kaydediliyor..." : isEdit ? "Değişiklikleri Kaydet" : "Ürünü Oluştur"}
          </button>
        </div>
      </form>

      {/* Varyasyonlar (Sadece düzenleme modunda) */}
      {isEdit && productType === 1 && (
        <section className="rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-4">
          <h2 className="font-serif text-xl text-primary">Varyasyonlar</h2>
          {variants.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="border-b border-sage/30 text-xs text-text-muted">
                  <tr>
                    <th className="py-2 pr-3">SKU</th>
                    <th className="py-2 pr-3">Seçenek</th>
                    <th className="py-2 pr-3">Fiyat (TRY)</th>
                    <th className="py-2 pr-3">Mevcut Stok</th>
                    <th className="py-2 text-right">İşlem</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-sage/20">
                  {variants.map((v) => (
                    <tr key={v.id}>
                      <td className="py-2 pr-3 font-mono text-xs">{v.sku}</td>
                      <td className="py-2 pr-3">
                        {v.optionName}: {v.optionValue}
                      </td>
                      <td className="py-2 pr-3">{v.price}</td>
                      <td className="py-2 pr-3">{v.availableStock}</td>
                      <td className="py-2 text-right space-x-2">
                        <button
                          type="button"
                          onClick={() => {
                            setEditingVariantId(v.id);
                            setVSku(v.sku);
                            setVOptionName(v.optionName);
                            setVOptionValue(v.optionValue);
                            setVPrice(String(v.price));
                          }}
                          className="text-xs text-primary underline"
                        >
                          Düzenle
                        </button>
                        <button
                          type="button"
                          onClick={() => handleDeleteVariant(v.id)}
                          className="text-xs text-accent-dark underline"
                        >
                          Sil
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          <form onSubmit={handleSaveVariant} className="grid grid-cols-1 sm:grid-cols-5 gap-3 pt-2 border-t border-sage/20">
            <Field label="SKU" required>
              <TextInput value={vSku} onChange={(e) => setVSku(e.target.value)} required />
            </Field>
            <Field label="Özellik Adı" required>
              <TextInput value={vOptionName} onChange={(e) => setVOptionName(e.target.value)} required />
            </Field>
            <Field label="Değer" required>
              <TextInput value={vOptionValue} onChange={(e) => setVOptionValue(e.target.value)} required />
            </Field>
            <Field label="Fiyat (TRY)" required>
              <TextInput type="number" step="0.01" value={vPrice} onChange={(e) => setVPrice(e.target.value)} required />
            </Field>
            <div className="flex items-end gap-2">
              {!editingVariantId && (
                <div className="w-20">
                  <Field label="Stok">
                    <TextInput type="number" min="0" value={vStock} onChange={(e) => setVStock(e.target.value)} />
                  </Field>
                </div>
              )}
              <button
                type="submit"
                disabled={savingVariant}
                className="px-3 py-2 rounded-md bg-secondary text-white text-xs font-medium hover:bg-secondary-dark h-[38px]"
              >
                {editingVariantId ? "Güncelle" : "Ekle"}
              </button>
            </div>
          </form>
        </section>
      )}

      {/* Çoklu Görsel Yükleme (Sadece düzenleme modunda) */}
      {isEdit && (
        <section className="rounded-xl border border-sage/30 bg-white/85 p-6 shadow-sm space-y-4">
          <h2 className="font-serif text-xl text-primary">Ürün Görselleri</h2>
          <div
            onDragOver={(e) => {
              e.preventDefault();
              setDragOver(true);
            }}
            onDragLeave={() => setDragOver(false)}
            onDrop={(e) => {
              e.preventDefault();
              setDragOver(false);
              handleUploadFiles(e.dataTransfer.files);
            }}
            className={`rounded-xl border-2 border-dashed p-6 text-center transition-colors ${
              dragOver ? "border-primary bg-surface/60" : "border-sage/50 bg-background/50"
            }`}
          >
            <p className="text-sm text-text-muted mb-2">
              {uploadingImage
                ? "Görseller yükleniyor..."
                : "Görselleri buraya sürükleyip bırakın veya seçin (çoklu seçim desteklenir)."}
            </p>
            <label className="inline-block px-4 py-2 rounded-md bg-primary text-white text-xs font-medium cursor-pointer hover:bg-primary-light">
              Dosya Seç
              <input
                type="file"
                accept="image/*"
                multiple
                className="hidden"
                disabled={uploadingImage}
                onChange={(e) => handleUploadFiles(e.target.files)}
              />
            </label>
          </div>

          {images.length > 0 && (
            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              {images.map((img, idx) => (
                <div
                  key={img.id}
                  className="rounded-lg border border-sage/30 bg-white p-3 flex gap-3 items-start"
                >
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img
                    src={img.url400}
                    alt={img.altTextTr ?? "Ürün görseli"}
                    className="h-20 w-20 rounded-md object-cover border border-sage/20 shrink-0"
                  />
                  <div className="flex-1 min-w-0 space-y-2">
                    <div className="flex items-center justify-between gap-2">
                      <label className="inline-flex items-center gap-1.5 text-xs font-medium text-primary cursor-pointer">
                        <input
                          type="radio"
                          name="primaryImage"
                          checked={img.isPrimary}
                          onChange={() => handleUpdateImageMeta(img, { isPrimary: true })}
                        />
                        <span>Ana Görsel</span>
                      </label>
                      <div className="flex items-center gap-1">
                        <button
                          type="button"
                          disabled={idx === 0}
                          onClick={() => handleMoveImage(idx, -1)}
                          className="px-2 py-0.5 rounded border border-sage/40 text-xs disabled:opacity-30"
                        >
                          ↑
                        </button>
                        <button
                          type="button"
                          disabled={idx === images.length - 1}
                          onClick={() => handleMoveImage(idx, 1)}
                          className="px-2 py-0.5 rounded border border-sage/40 text-xs disabled:opacity-30"
                        >
                          ↓
                        </button>
                        <button
                          type="button"
                          onClick={() => handleDeleteImage(img.id)}
                          className="px-2 py-0.5 rounded border border-accent/40 text-xs text-accent-dark"
                        >
                          Sil
                        </button>
                      </div>
                    </div>
                    <div className="grid grid-cols-2 gap-2">
                      <input
                        type="text"
                        defaultValue={img.altTextTr ?? ""}
                        placeholder="Alt metin (TR)"
                        onBlur={(e) => {
                          if (e.target.value !== (img.altTextTr ?? "")) {
                            handleUpdateImageMeta(img, { altTextTr: e.target.value });
                          }
                        }}
                        className="rounded border border-sage/40 px-2 py-1 text-xs"
                      />
                      <input
                        type="text"
                        defaultValue={img.altTextEn ?? ""}
                        placeholder="Alt text (EN)"
                        onBlur={(e) => {
                          if (e.target.value !== (img.altTextEn ?? "")) {
                            handleUpdateImageMeta(img, { altTextEn: e.target.value });
                          }
                        }}
                        className="rounded border border-sage/40 px-2 py-1 text-xs"
                      />
                    </div>
                  </div>
                </div>
              ))}
            </div>
          )}
        </section>
      )}

      <ConfirmDialog
        open={confirmDeleteProduct}
        title="Ürünü Sil"
        description="Bu ürün pasife alınarak silinecektir (soft delete). Onaylıyor musunuz?"
        confirmLabel="Evet, Sil"
        busy={deletingProduct}
        onConfirm={handleDeleteProduct}
        onCancel={() => setConfirmDeleteProduct(false)}
      />
    </div>
  );
}
