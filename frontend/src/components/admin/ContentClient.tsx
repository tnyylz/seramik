"use client";

import React, { useCallback, useEffect, useState } from "react";
import {
  adminApi,
  type AdminBlogPostDto,
  type AdminGalleryItemDto,
  type AdminPageDto,
  type BlogPostTranslationInput,
  type PageTranslationInput,
} from "@/lib/admin-api";
import { CheckboxField, Field, TextAreaInput, TextInput } from "./FormFields";
import { useToast } from "./ToastProvider";

const PAGE_PRESETS = ["hakkimizda", "sss", "kvkk", "mesafeli-satis", "iade"];

const emptyPageTrans = (locale: "tr" | "en"): PageTranslationInput => ({
  locale,
  title: "",
  body: "",
  metaTitle: "",
  metaDescription: "",
});

const emptyBlogTrans = (locale: "tr" | "en"): BlogPostTranslationInput => ({
  locale,
  title: "",
  slug: "",
  excerpt: "",
  body: "",
  metaTitle: "",
  metaDescription: "",
});

export function ContentClient() {
  const { notify } = useToast();
  const [tab, setTab] = useState<"pages" | "blog" | "gallery">("pages");
  const [loading, setLoading] = useState(true);

  const [pages, setPages] = useState<AdminPageDto[]>([]);
  const [posts, setPosts] = useState<AdminBlogPostDto[]>([]);
  const [gallery, setGallery] = useState<AdminGalleryItemDto[]>([]);

  // Page Modal
  const [pageModal, setPageModal] = useState(false);
  const [editingPageId, setEditingPageId] = useState<string | null>(null);
  const [pageSlug, setPageSlug] = useState("hakkimizda");
  const [pagePub, setPagePub] = useState(true);
  const [pageLoc, setPageLoc] = useState<"tr" | "en">("tr");
  const [pageTr, setPageTr] = useState<PageTranslationInput>(emptyPageTrans("tr"));
  const [pageEn, setPageEn] = useState<PageTranslationInput>(emptyPageTrans("en"));

  // Blog Modal
  const [blogModal, setBlogModal] = useState(false);
  const [editingBlogId, setEditingBlogId] = useState<string | null>(null);
  const [blogPub, setBlogPub] = useState(true);
  const [blogPubAt, setBlogPubAt] = useState("");
  const [blogLoc, setBlogLoc] = useState<"tr" | "en">("tr");
  const [blogTr, setBlogTr] = useState<BlogPostTranslationInput>(emptyBlogTrans("tr"));
  const [blogEn, setBlogEn] = useState<BlogPostTranslationInput>(emptyBlogTrans("en"));

  // Gallery Form
  const [gFile, setGFile] = useState<File | null>(null);
  const [gTitleTr, setGTitleTr] = useState("");
  const [gCaptionTr, setGCaptionTr] = useState("");
  const [gSort, setGSort] = useState("0");

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const [p, b, g] = await Promise.all([
        adminApi.getPages(),
        adminApi.getBlogPosts({ page: 1, pageSize: 50 }),
        adminApi.getGallery(),
      ]);
      setPages(p);
      setPosts(b.items);
      setGallery(g);
    } catch (err) {
      notify(err instanceof Error ? err.message : "İçerikler yüklenemedi.", "error");
    } finally {
      setLoading(false);
    }
  }, [notify]);

  useEffect(() => {
    load();
  }, [load]);

  const handleSavePage = async (e: React.FormEvent) => {
    e.preventDefault();
    const translations = [pageTr];
    if (pageEn.title.trim()) translations.push(pageEn);
    try {
      if (editingPageId) {
        await adminApi.updatePage(editingPageId, { slug: pageSlug, isPublished: pagePub, translations });
        notify("Sayfa güncellendi.", "success");
      } else {
        await adminApi.createPage({ slug: pageSlug, isPublished: pagePub, translations });
        notify("Sayfa oluşturuldu.", "success");
      }
      setPageModal(false);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Sayfa kaydedilemedi.", "error");
    }
  };

  const handleSaveBlog = async (e: React.FormEvent) => {
    e.preventDefault();
    const translations = [blogTr];
    if (blogEn.title.trim() && blogEn.slug.trim()) translations.push(blogEn);
    try {
      const payload = {
        isPublished: blogPub,
        publishedAt: blogPubAt ? new Date(blogPubAt).toISOString() : null,
        translations,
      };
      if (editingBlogId) {
        await adminApi.updateBlogPost(editingBlogId, payload);
        notify("Blog yazısı güncellendi.", "success");
      } else {
        await adminApi.createBlogPost(payload);
        notify("Blog yazısı oluşturuldu.", "success");
      }
      setBlogModal(false);
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Blog kaydedilemedi.", "error");
    }
  };

  const handleUploadGallery = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!gFile || !gTitleTr.trim()) return;
    try {
      await adminApi.createGalleryItem(gFile, {
        titleTr: gTitleTr.trim(),
        captionTr: gCaptionTr.trim() || undefined,
        sortOrder: Number(gSort) || 0,
        isPublished: true,
      });
      setGFile(null);
      setGTitleTr("");
      setGCaptionTr("");
      notify("Galeri öğesi eklendi.", "success");
      await load();
    } catch (err) {
      notify(err instanceof Error ? err.message : "Galeri eklenemedi.", "error");
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="font-serif text-3xl text-primary">İçerik Yönetimi</h1>
          <p className="text-sm text-text-muted mt-1">
            Sayfalar (Markdown, sunucuda XSS temizlemeli), Blog yazıları ve Galeri.
          </p>
        </div>
        <div className="flex rounded-md border border-sage/40 overflow-hidden text-xs font-medium">
          {(["pages", "blog", "gallery"] as const).map((t) => (
            <button
              key={t}
              type="button"
              onClick={() => setTab(t)}
              className={`px-4 py-2 ${tab === t ? "bg-primary text-white" : "bg-white"}`}
            >
              {t === "pages" ? "Sayfalar" : t === "blog" ? "Blog" : "Galeri"}
            </button>
          ))}
        </div>
      </div>

      {loading ? (
        <div className="text-sm text-text-muted py-12">Yükleniyor...</div>
      ) : tab === "pages" ? (
        <div className="space-y-4">
          <div className="flex justify-end">
            <button
              type="button"
              onClick={() => {
                setEditingPageId(null);
                setPageSlug("hakkimizda");
                setPagePub(true);
                setPageTr(emptyPageTrans("tr"));
                setPageEn(emptyPageTrans("en"));
                setPageModal(true);
              }}
              className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium"
            >
              + Yeni Sayfa
            </button>
          </div>
          <div className="rounded-xl border border-sage/30 bg-white/85 divide-y divide-sage/20">
            {pages.map((p) => (
              <div key={p.id} className="p-4 flex items-center justify-between gap-4">
                <div>
                  <div className="font-medium text-primary">
                    /{p.slug} — {p.translations.find((t) => t.locale === "tr")?.title ?? "-"}
                  </div>
                  <div className="text-xs text-text-muted">{p.isPublished ? "Yayında" : "Taslak"}</div>
                </div>
                <button
                  type="button"
                  onClick={() => {
                    setEditingPageId(p.id);
                    setPageSlug(p.slug);
                    setPagePub(p.isPublished);
                    setPageTr(p.translations.find((t) => t.locale === "tr") ?? emptyPageTrans("tr"));
                    setPageEn(p.translations.find((t) => t.locale === "en") ?? emptyPageTrans("en"));
                    setPageModal(true);
                  }}
                  className="px-3 py-1 rounded border border-sage/50 text-xs text-primary"
                >
                  Düzenle
                </button>
              </div>
            ))}
          </div>
        </div>
      ) : tab === "blog" ? (
        <div className="space-y-4">
          <div className="flex justify-end">
            <button
              type="button"
              onClick={() => {
                setEditingBlogId(null);
                setBlogPub(true);
                setBlogPubAt(new Date().toISOString().slice(0, 10));
                setBlogTr(emptyBlogTrans("tr"));
                setBlogEn(emptyBlogTrans("en"));
                setBlogModal(true);
              }}
              className="px-4 py-2 rounded-md bg-accent text-white text-sm font-medium"
            >
              + Yeni Blog Yazısı
            </button>
          </div>
          <div className="rounded-xl border border-sage/30 bg-white/85 divide-y divide-sage/20">
            {posts.map((b) => {
              const tr = b.translations.find((t) => t.locale === "tr");
              return (
                <div key={b.id} className="p-4 flex flex-wrap items-center justify-between gap-4">
                  <div className="flex items-center gap-3">
                    {b.coverUrl && (
                      // eslint-disable-next-line @next/next/no-img-element
                      <img src={b.coverUrl} alt="" className="h-12 w-12 rounded object-cover" />
                    )}
                    <div>
                      <div className="font-medium text-primary">{tr?.title ?? "-"}</div>
                      <div className="text-xs text-text-muted">
                        /{tr?.slug ?? "-"} · {b.isPublished ? "Yayında" : "Taslak"}
                      </div>
                    </div>
                  </div>
                  <div className="flex items-center gap-2">
                    <label className="px-2.5 py-1 rounded border border-sage/50 text-xs cursor-pointer">
                      Kapak Yükle
                      <input
                        type="file"
                        accept="image/*"
                        className="hidden"
                        onChange={async (e) => {
                          const f = e.target.files?.[0];
                          if (!f) return;
                          await adminApi.uploadBlogCover(b.id, f);
                          notify("Kapak görseli güncellendi.", "success");
                          await load();
                        }}
                      />
                    </label>
                    <button
                      type="button"
                      onClick={() => {
                        setEditingBlogId(b.id);
                        setBlogPub(b.isPublished);
                        setBlogPubAt(b.publishedAt ? b.publishedAt.slice(0, 10) : "");
                        setBlogTr(b.translations.find((t) => t.locale === "tr") ?? emptyBlogTrans("tr"));
                        setBlogEn(b.translations.find((t) => t.locale === "en") ?? emptyBlogTrans("en"));
                        setBlogModal(true);
                      }}
                      className="px-3 py-1 rounded border border-sage/50 text-xs text-primary"
                    >
                      Düzenle
                    </button>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      ) : (
        <div className="space-y-6">
          <form
            onSubmit={handleUploadGallery}
            className="rounded-xl border border-sage/30 bg-white/85 p-5 grid grid-cols-1 sm:grid-cols-5 gap-3 items-end"
          >
            <Field label="Görsel" required>
              <input
                type="file"
                accept="image/*"
                required
                onChange={(e) => setGFile(e.target.files?.[0] ?? null)}
                className="text-xs"
              />
            </Field>
            <Field label="Başlık / Alt Metin (TR)" required>
              <TextInput value={gTitleTr} onChange={(e) => setGTitleTr(e.target.value)} required />
            </Field>
            <Field label="Açıklama">
              <TextInput value={gCaptionTr} onChange={(e) => setGCaptionTr(e.target.value)} />
            </Field>
            <Field label="Sıra">
              <TextInput type="number" value={gSort} onChange={(e) => setGSort(e.target.value)} />
            </Field>
            <button type="submit" className="px-4 py-2 rounded-md bg-primary text-white text-sm h-[38px]">
              Ekle
            </button>
          </form>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-4">
            {gallery.map((g) => (
              <div key={g.id} className="rounded-xl border border-sage/30 bg-white p-3 space-y-2">
                {/* eslint-disable-next-line @next/next/no-img-element */}
                <img src={g.imageUrl} alt={g.translations[0]?.title ?? ""} className="h-36 w-full object-cover rounded" />
                <div className="text-xs font-medium truncate">{g.translations[0]?.title ?? "-"}</div>
                <div className="flex items-center justify-between text-xs text-text-muted">
                  <span>Sıra: {g.sortOrder}</span>
                  <button
                    type="button"
                    onClick={async () => {
                      await adminApi.deleteGalleryItem(g.id);
                      notify("Silindi.", "success");
                      await load();
                    }}
                    className="text-accent-dark underline"
                  >
                    Sil
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Page Modal */}
      {pageModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleSavePage}
            className="w-full max-w-2xl rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4 max-h-[90vh] overflow-y-auto"
          >
            <div className="flex items-center justify-between">
              <h3 className="font-serif text-xl text-primary">Sayfa Düzenle</h3>
              <div className="flex rounded border border-sage/40 overflow-hidden text-xs">
                <button type="button" onClick={() => setPageLoc("tr")} className={`px-3 py-1 ${pageLoc === "tr" ? "bg-primary text-white" : "bg-white"}`}>TR</button>
                <button type="button" onClick={() => setPageLoc("en")} className={`px-3 py-1 ${pageLoc === "en" ? "bg-primary text-white" : "bg-white"}`}>EN</button>
              </div>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <Field label="Slug (Örn: hakkimizda, sss, kvkk)" required>
                <TextInput list="page-slug-presets" value={pageSlug} onChange={(e) => setPageSlug(e.target.value)} required />
                <datalist id="page-slug-presets">
                  {PAGE_PRESETS.map((s) => <option key={s} value={s} />)}
                </datalist>
              </Field>
              <div className="pt-6">
                <CheckboxField label="Yayında" checked={pagePub} onChange={setPagePub} />
              </div>
            </div>
            <Field label={`Başlık (${pageLoc.toUpperCase()})`} required={pageLoc === "tr"}>
              <TextInput
                value={pageLoc === "tr" ? pageTr.title : pageEn.title}
                onChange={(e) =>
                  pageLoc === "tr"
                    ? setPageTr({ ...pageTr, title: e.target.value })
                    : setPageEn({ ...pageEn, title: e.target.value })
                }
              />
            </Field>
            <Field label={`Markdown İçerik (${pageLoc.toUpperCase()})`} hint="# Başlık, **kalın**, *italik*, - liste, [link](https://...)">
              <TextAreaInput
                rows={8}
                value={pageLoc === "tr" ? pageTr.body : pageEn.body}
                onChange={(e) =>
                  pageLoc === "tr"
                    ? setPageTr({ ...pageTr, body: e.target.value })
                    : setPageEn({ ...pageEn, body: e.target.value })
                }
              />
            </Field>
            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setPageModal(false)} className="px-4 py-2 rounded-md border border-sage/50 text-sm">Vazgeç</button>
              <button type="submit" className="px-4 py-2 rounded-md bg-primary text-white text-sm">Kaydet</button>
            </div>
          </form>
        </div>
      )}

      {/* Blog Modal */}
      {blogModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <form
            onSubmit={handleSaveBlog}
            className="w-full max-w-2xl rounded-xl border border-sage/40 bg-background p-6 shadow-xl space-y-4 max-h-[90vh] overflow-y-auto"
          >
            <div className="flex items-center justify-between">
              <h3 className="font-serif text-xl text-primary">Blog Yazısı</h3>
              <div className="flex rounded border border-sage/40 overflow-hidden text-xs">
                <button type="button" onClick={() => setBlogLoc("tr")} className={`px-3 py-1 ${blogLoc === "tr" ? "bg-primary text-white" : "bg-white"}`}>TR</button>
                <button type="button" onClick={() => setBlogLoc("en")} className={`px-3 py-1 ${blogLoc === "en" ? "bg-primary text-white" : "bg-white"}`}>EN</button>
              </div>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <Field label="Yayın Tarihi">
                <TextInput type="date" value={blogPubAt} onChange={(e) => setBlogPubAt(e.target.value)} />
              </Field>
              <div className="pt-6">
                <CheckboxField label="Yayında" checked={blogPub} onChange={setBlogPub} />
              </div>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <Field label={`Başlık (${blogLoc.toUpperCase()})`} required={blogLoc === "tr"}>
                <TextInput
                  value={blogLoc === "tr" ? blogTr.title : blogEn.title}
                  onChange={(e) =>
                    blogLoc === "tr"
                      ? setBlogTr({ ...blogTr, title: e.target.value })
                      : setBlogEn({ ...blogEn, title: e.target.value })
                  }
                />
              </Field>
              <Field label={`Slug (${blogLoc.toUpperCase()})`} required={blogLoc === "tr"}>
                <TextInput
                  value={blogLoc === "tr" ? blogTr.slug : blogEn.slug}
                  onChange={(e) =>
                    blogLoc === "tr"
                      ? setBlogTr({ ...blogTr, slug: e.target.value })
                      : setBlogEn({ ...blogEn, slug: e.target.value })
                  }
                />
              </Field>
            </div>
            <Field label={`Özet (${blogLoc.toUpperCase()})`}>
              <TextInput
                value={blogLoc === "tr" ? blogTr.excerpt ?? "" : blogEn.excerpt ?? ""}
                onChange={(e) =>
                  blogLoc === "tr"
                    ? setBlogTr({ ...blogTr, excerpt: e.target.value })
                    : setBlogEn({ ...blogEn, excerpt: e.target.value })
                }
              />
            </Field>
            <Field label={`Markdown İçerik (${blogLoc.toUpperCase()})`}>
              <TextAreaInput
                rows={8}
                value={blogLoc === "tr" ? blogTr.body : blogEn.body}
                onChange={(e) =>
                  blogLoc === "tr"
                    ? setBlogTr({ ...blogTr, body: e.target.value })
                    : setBlogEn({ ...blogEn, body: e.target.value })
                }
              />
            </Field>
            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setBlogModal(false)} className="px-4 py-2 rounded-md border border-sage/50 text-sm">Vazgeç</button>
              <button type="submit" className="px-4 py-2 rounded-md bg-primary text-white text-sm">Kaydet</button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
