---
description: EF Core migration oluşturma, uygulama ve şema doğrulama akışı
---
1. Migration oluştur: `dotnet ef migrations add <Ad> --project backend/src/Seramik.Infrastructure --startup-project backend/src/Seramik.Api`.
2. Üretilen migration dosyasında yıkıcı işlem (`DropColumn`, `DropTable`, `AlterColumn` veri kaybı) var mı kontrol et; varsa dur ve kullanıcıya sor.
3. Migration'ı `seramik_dev` ve `seramik_test` veritabanlarına uygula.
4. EF'nin ifade edemediği elle SQL kısıtı eklendiyse `docs/er-diagram.md` içindeki "Elle eklenen SQL kısıtları" listesine yaz.
5. Yalnızca şema ve kısıt testlerini çalıştır: `dotnet test backend/Seramik.slnx --filter "Constraint"`.
