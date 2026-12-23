---
description: Faz sonu tam derleme, test, frontend build ve git durum özeti
---
1. `dotnet build backend/Seramik.slnx` çalıştır.
2. `dotnet test backend/Seramik.slnx` çalıştır.
3. `cd frontend && npm run build` çalıştır.
4. Hata varsa düzeltip ilgili komutu tekrar dene; kırmızı kalan varsa raporla.
5. `git status -s` çıktısını özetle; commit ATMA, yalnızca önerilen commit mesajını yaz.
