---
description: Yeni backend API endpoint'i ekleme akışı
---
1. `docs/PROJECT_MAP.md` üzerinden ilgili modülün yollarını bul.
2. Application katmanında istek/yanıt DTO'larını ve FluentValidation doğrulayıcısını yaz.
3. Servis metodunu `IAppDbContext` ile yaz; okuma sorgularında `AsNoTracking()` kullan, N+1 sorgudan kaçın.
4. Controller'da endpoint'i ekle; yetki attribute'u, antiforgery ve sahiplik (IDOR) kontrolünü doğrula.
5. `backend/tests/Seramik.IntegrationTests/` altında entegrasyon testini ekle.
6. Yalnızca ilgili testi çalıştır: `dotnet test backend/Seramik.slnx --filter <TestAdı>`.
7. En fazla 5 satırlık özet rapor yaz.
