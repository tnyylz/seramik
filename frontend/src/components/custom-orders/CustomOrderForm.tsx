"use client";

import { useState } from "react";
import { useSearchParams } from "next/navigation";
import { useLocale, useTranslations } from "next-intl";
import { useRouter } from "@/i18n/routing";
import { ApiError } from "@/lib/auth-api";
import { customOrdersApi } from "@/lib/custom-orders-api";

export function CustomOrderForm() {
  const t = useTranslations("customOrdersPage");
  const locale = useLocale();
  const router = useRouter();
  const searchParams = useSearchParams();
  const refProduct = searchParams.get("ref");

  const [description, setDescription] = useState(
    refProduct
      ? locale === "en"
        ? `Custom order request inspired by "${refProduct}": `
        : `"${refProduct}" benzeri özel üretim talebi: `
      : ""
  );
  const [desiredDate, setDesiredDate] = useState("");
  const [budgetMin, setBudgetMin] = useState("");
  const [budgetMax, setBudgetMax] = useState("");
  const [files, setFiles] = useState<File[]>([]);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const selected = Array.from(e.target.files ?? []);
    const merged = [...files, ...selected].slice(0, 5);
    setFiles(merged);
    e.target.value = "";
  };

  const removeFile = (idx: number) => {
    setFiles((prev) => prev.filter((_, i) => i !== idx));
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);

    try {
      const formData = new FormData();
      formData.append("description", description.trim());
      if (desiredDate) formData.append("desiredDate", desiredDate);
      if (budgetMin) formData.append("budgetMin", budgetMin);
      if (budgetMax) formData.append("budgetMax", budgetMax);
      formData.append("locale", locale);
      for (const f of files) {
        formData.append("files", f);
      }

      const created = await customOrdersApi.create(formData);
      router.push(`/hesabim/ozel-siparisler?id=${encodeURIComponent(created.id)}`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Talep gönderilirken bir hata oluştu.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <form
      onSubmit={handleSubmit}
      className="bg-white/80 border border-sage/30 rounded-2xl p-6 sm:p-8 space-y-6"
    >
      {error && (
        <div className="p-3.5 rounded-lg bg-accent/10 border border-accent/30 text-sm text-accent-dark font-sans">
          {error}
        </div>
      )}

      <div className="space-y-2">
        <label htmlFor="custom-desc" className="block text-sm font-medium text-text font-sans">
          {t("descriptionLabel")} *
        </label>
        <textarea
          id="custom-desc"
          required
          minLength={10}
          maxLength={4000}
          rows={5}
          value={description}
          onChange={(e) => setDescription(e.target.value)}
          placeholder={t("descriptionPlaceholder")}
          className="w-full px-3.5 py-2.5 rounded-lg border border-sage/50 bg-background text-sm focus:outline-none focus:border-primary"
        />
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
        <div className="space-y-1.5">
          <label htmlFor="desired-date" className="block text-sm font-medium text-text font-sans">
            {t("desiredDateLabel")}
          </label>
          <input
            id="desired-date"
            type="date"
            value={desiredDate}
            onChange={(e) => setDesiredDate(e.target.value)}
            className="w-full px-3 py-2 rounded-lg border border-sage/50 bg-background text-sm"
          />
        </div>

        <div className="space-y-1.5">
          <label htmlFor="budget-min" className="block text-sm font-medium text-text font-sans">
            {t("budgetMinLabel")}
          </label>
          <input
            id="budget-min"
            type="number"
            min="0"
            step="50"
            value={budgetMin}
            onChange={(e) => setBudgetMin(e.target.value)}
            className="w-full px-3 py-2 rounded-lg border border-sage/50 bg-background text-sm"
          />
        </div>

        <div className="space-y-1.5">
          <label htmlFor="budget-max" className="block text-sm font-medium text-text font-sans">
            {t("budgetMaxLabel")}
          </label>
          <input
            id="budget-max"
            type="number"
            min="0"
            step="50"
            value={budgetMax}
            onChange={(e) => setBudgetMax(e.target.value)}
            className="w-full px-3 py-2 rounded-lg border border-sage/50 bg-background text-sm"
          />
        </div>
      </div>

      <div className="space-y-2">
        <label htmlFor="ref-files" className="block text-sm font-medium text-text font-sans">
          {t("filesLabel")}
        </label>
        <input
          id="ref-files"
          type="file"
          accept="image/jpeg,image/png,image/webp"
          multiple
          disabled={files.length >= 5}
          onChange={handleFileChange}
          className="block w-full text-sm text-text-muted file:mr-4 file:py-2 file:px-4 file:rounded-md file:border-0 file:text-sm file:font-medium file:bg-surface file:text-primary hover:file:bg-sage/40"
        />

        {files.length > 0 && (
          <ul className="space-y-1.5 pt-2">
            {files.map((f, idx) => (
              <li
                key={`${f.name}-${idx}`}
                className="flex items-center justify-between px-3 py-2 rounded-md bg-surface/60 text-xs font-sans"
              >
                <span className="truncate max-w-xs">{f.name}</span>
                <button
                  type="button"
                  onClick={() => removeFile(idx)}
                  className="text-accent-dark hover:underline ml-3 cursor-pointer"
                >
                  ×
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>

      <button
        type="submit"
        disabled={submitting}
        className="w-full sm:w-auto px-7 py-3 rounded-lg bg-primary text-text-on-primary font-sans font-medium hover:bg-primary-dark transition-colors disabled:opacity-60 cursor-pointer"
      >
        {submitting ? t("submitting") : t("submitButton")}
      </button>
    </form>
  );
}
