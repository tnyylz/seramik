"use client";

import React, { useCallback, useEffect, useState } from "react";
import { fetchMe } from "@/lib/auth-api";

interface PublicReview {
  id: string;
  rating: number;
  title?: string | null;
  body: string;
  displayName: string;
  createdAt: string;
}

async function getCsrf(): Promise<string> {
  const res = await fetch("/api/v1/auth/csrf", { credentials: "include", cache: "no-store" });
  const data = (await res.json()) as { token: string };
  return data.token;
}

export function ProductReviewsSection({ productId, locale }: { productId: string; locale: string }) {
  const [reviews, setReviews] = useState<PublicReview[]>([]);
  const [authenticated, setAuthenticated] = useState(false);
  const [rating, setRating] = useState(5);
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);

  const load = useCallback(async () => {
    const res = await fetch(`/api/v1/products/${productId}/reviews`, { cache: "no-store" });
    if (res.ok) setReviews(await res.json());
  }, [productId]);

  useEffect(() => {
    load();
    fetchMe().then((me) => setAuthenticated(me.authenticated)).catch(() => {});
  }, [load]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    setMsg(null);
    setErr(null);
    try {
      const csrf = await getCsrf();
      const res = await fetch(`/api/v1/products/${productId}/reviews`, {
        method: "POST",
        credentials: "include",
        headers: { "Content-Type": "application/json", "X-XSRF-TOKEN": csrf },
        body: JSON.stringify({ rating, title: title.trim() || null, body: body.trim() }),
      });
      if (!res.ok) throw new Error(locale === "en" ? "Could not submit review." : "Yorum gönderilemedi.");
      setTitle("");
      setBody("");
      setMsg(
        locale === "en"
          ? "Your review has been submitted and will be published after approval."
          : "Yorumunuz alındı, onaylandıktan sonra yayınlanacaktır."
      );
    } catch (e) {
      setErr(e instanceof Error ? e.message : "Hata oluştu.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <section className="mt-14 pt-10 border-t border-sage/30 space-y-6">
      <h2 className="font-serif text-2xl text-primary">
        {locale === "en" ? `Reviews (${reviews.length})` : `Müşteri Yorumları (${reviews.length})`}
      </h2>

      {reviews.length === 0 ? (
        <p className="text-sm text-text-muted">
          {locale === "en" ? "No reviews yet." : "Henüz onaylanmış yorum bulunmuyor."}
        </p>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {reviews.map((r) => (
            <div key={r.id} className="rounded-xl border border-sage/30 bg-white/80 p-4 space-y-2">
              <div className="flex items-center justify-between text-xs text-text-muted">
                <span className="font-medium text-text">{r.displayName}</span>
                <span className="text-accent">{"★".repeat(r.rating)}</span>
              </div>
              {r.title && <div className="font-medium text-sm text-primary">{r.title}</div>}
              <p className="text-sm text-text-muted">{r.body}</p>
            </div>
          ))}
        </div>
      )}

      {authenticated && (
        <form onSubmit={handleSubmit} className="max-w-xl rounded-xl border border-sage/30 bg-white/80 p-5 space-y-3">
          <h3 className="font-serif text-lg text-primary">
            {locale === "en" ? "Write a Review" : "Yorum Yaz"}
          </h3>
          {msg && <p className="text-xs text-primary bg-surface p-2 rounded">{msg}</p>}
          {err && <p className="text-xs text-accent-dark bg-accent/10 p-2 rounded">{err}</p>}
          <div className="flex items-center gap-3 text-xs">
            <label>{locale === "en" ? "Rating:" : "Puan:"}</label>
            <select
              value={rating}
              onChange={(e) => setRating(Number(e.target.value))}
              className="rounded border border-sage/50 px-2 py-1"
            >
              {[5, 4, 3, 2, 1].map((n) => (
                <option key={n} value={n}>{n} ★</option>
              ))}
            </select>
          </div>
          <input
            type="text"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            placeholder={locale === "en" ? "Title (optional)" : "Başlık (opsiyonel)"}
            className="w-full rounded-md border border-sage/50 px-3 py-1.5 text-sm"
          />
          <textarea
            rows={3}
            value={body}
            onChange={(e) => setBody(e.target.value)}
            placeholder={locale === "en" ? "Your review..." : "Deneyiminizi paylaşın..."}
            className="w-full rounded-md border border-sage/50 px-3 py-1.5 text-sm"
            required
          />
          <button
            type="submit"
            disabled={submitting}
            className="px-4 py-2 rounded-md bg-primary text-white text-xs font-medium hover:bg-primary-light disabled:opacity-50"
          >
            {submitting ? "..." : locale === "en" ? "Submit Review" : "Yorumu Gönder"}
          </button>
        </form>
      )}
    </section>
  );
}
