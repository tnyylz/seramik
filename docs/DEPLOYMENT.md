# Toprak & Sır — Üretim (Production) Yayın Rehberi

## 1. Zorunlu Ortam Değişkenleri

### Backend (`Seramik.Api`)
- `ASPNETCORE_ENVIRONMENT=Production`
- `ConnectionStrings__Default`: PostgreSQL bağlantı dizesi
- `GiftCard__HmacSecret`: En az 32 baytlık rastgele gizli anahtar
- `Auth__RequireAdminTwoFactor=true`
- `Cors__AllowedOrigins__0`: `https://<alan-adi>`
- `Frontend__BaseUrl`: `https://<alan-adi>`
- `Iyzico__ApiKey`, `Iyzico__SecretKey`, `Iyzico__BaseUrl`, `Iyzico__CallbackUrl`
- `Email__Provider=Smtp`, `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUser`, `Email__SmtpPass`, `Email__FromAddress`
- `Storage__RootPath`: Kalıcı disk yolu (ör. `/var/seramik/uploads`)

### Frontend (`frontend`)
- `NODE_ENV=production`
- `API_INTERNAL_URL`: Backend iç adresi (ör. `http://127.0.0.1:5080`)
- `NEXT_PUBLIC_SITE_URL`: `https://<alan-adi>`

## 2. Veritabanı ve Migration
```bash
dotnet ef database update --project backend/src/Seramik.Infrastructure --startup-project backend/src/Seramik.Api
```
- İlk kurulumda PostgreSQL günlük otomatik `pg_dump` yedeklemesi yapılandırılmalıdır.

## 3. Yayın Öncesi Doğrulama
1. `dotnet build backend/Seramik.slnx`
2. `dotnet test backend/Seramik.slnx`
3. `cd frontend && npm run build`
4. Reverse proxy (Nginx/Caddy) arkasında HTTPS zorunlu kılınmalı; `X-Forwarded-For` ve `X-Forwarded-Proto` başlıkları iletilmelidir.
