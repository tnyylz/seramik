---
description: Değişen projeler için hızlı derleme ve tip kontrolü
---
1. Backend değiştiyse yalnızca değişen projeyi derle: `dotnet build backend/src/<Proje>/<Proje>.csproj`.
2. Frontend'e dokunulduysa tip kontrolü çalıştır: `cd frontend && npx tsc --noEmit`.
3. Yalnızca hataları kısa ve net şekilde özetle.
