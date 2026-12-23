---
description: Yeni Next.js App Router sayfası ekleme akışı
---
1. `frontend/messages/tr.json` ve `frontend/messages/en.json` dosyalarına gerekli çeviri anahtarlarını ekle.
2. `frontend/src/app/[locale]/...` altında sunucu bileşeni (Server Component) olarak `page.tsx` oluştur; gerekmedikçe `"use client"` kullanma.
3. Görsellerde `next/image` kullan, `generateMetadata` ile metadata ve `tr`/`en` `hreflang` alternates tanımla.
4. Frontend tip kontrolünü çalıştır: `cd frontend && npx tsc --noEmit`.
5. En fazla 5 satırlık özet rapor yaz.
