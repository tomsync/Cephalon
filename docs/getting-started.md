# Getting Started

เอกสารนี้สำหรับ developer ใหม่ที่เพิ่งเปิด solution นี้ครั้งแรกและยังไม่รู้ว่าจะเริ่มตรงไหน

## 1. สิ่งที่ต้องรู้ก่อน

solution นี้เป็น .NET 10 API template ที่ใช้:

- `Minimal API`
- `Wolverine`
- `CQRS`
- `Cephalon.Core` เป็น shared runtime foundation
- `Cephalon.Extensions` เป็น shared lightweight reusable library
- `Snowfake.Ix` เป็น distributed ID core library
- `Snowfake.Ef` เป็น EF Core integration layer ของ Snowfake

sample business app ใน solution คือ `Neza`

## 2. เปิด solution แล้วควรดูอะไรบ้าง

ลำดับแนะนำ:

1. `README.md`
2. `docs/ai-handoff.md`
3. `docs/architecture.md`
4. `docs/vertical-slice.md`
5. `docs/design-patterns.md`
6. `Neza.Api/Program.cs`
7. `Neza.Features/*`
8. `docs/snowfake.md` ถ้าจะทำงานกับ entity IDs, tenant IDs หรือ persistence schema

## 3. รันโปรเจ็กต์ครั้งแรก

```powershell
dotnet tool restore
dotnet build Cephalon.slnx -m:1 /p:UseSharedCompilation=false
dotnet test Cephalon.slnx -m:1 /p:UseSharedCompilation=false
dotnet run --project Neza.Api\Neza.Api.csproj --launch-profile https
```

ถ้าจะรัน test แบบแยกขอบเขต:

```powershell
dotnet test Cephalon.Tests\Cephalon.Tests.csproj -m:1 /p:UseSharedCompilation=false
dotnet test Neza.Tests\Neza.Tests.csproj -m:1 /p:UseSharedCompilation=false
dotnet test Snowfake.Test\Snowfake.Test.csproj -m:1 /p:UseSharedCompilation=false
```

ถ้าใช้ local wildcard host:

```text
https://api.lvh.me:7224/scalar
```

## 4. อยากตาม request flow ต้องดูตรงไหน

ตัวอย่าง `GET /api/v1/users`

1. เริ่มที่ `Neza.Features/Users/UsersEndpoints.cs`
2. ดูว่า endpoint เรียก command/query อะไร
3. ไปที่ handler ใน `Neza.Features/Users`
4. ไปที่ repository ใน `Neza.Infrastructure/Users`
5. ถ้าจำเป็นค่อยไล่ต่อถึง `DbContext` mapping ใน `Cephalon.Core`

## 5. ถ้าจะเพิ่ม feature ใหม่ต้องทำยังไง

แนวทางทั่วไป:

1. สร้าง feature folder ใน `Neza.Features`
2. เพิ่ม requests/responses
3. เพิ่ม commands/queries และ handlers
4. เพิ่ม endpoint ที่ implement ผ่าน `IVersionedEndpoint`
5. ถ้ามี persistence logic เพิ่มใน `Neza.Infrastructure`
6. ถ้า code เริ่ม generic มากพอ ให้ย้ายขึ้น `Cephalon.Core` หรือ `Cephalon.Extensions`

ถ้ายังไม่คุ้นรูปแบบการจัดโค้ดนี้ แนะนำให้อ่าน `docs/vertical-slice.md` ก่อนเริ่มเพิ่ม feature ใหม่

## 6. ถ้าจะเพิ่ม reusable code ควรวางไว้ไหน

### วางใน `Cephalon.Core`

เมื่อ code นั้น:

- ต้องใช้ runtime
- เป็น middleware/startup/infrastructure
- เป็น persistence abstraction
- เป็น multi-tenancy/outbox/health/logging concern

### วางใน `Cephalon.Extensions`

เมื่อ code นั้น:

- เป็น helper/utils
- เป็น common model
- เป็น converter
- เป็น localization
- อยาก reuse กับ frontend ได้ด้วย

### วางใน `Snowfake.Ix` หรือ `Snowfake.Ef`

เมื่อ code นั้น:

- เกี่ยวกับ distributed ID generation, parsing, decomposition หรือ typed IDs ให้ดู `Snowfake.Ix`
- เกี่ยวกับ EF Core converters, `HasSnowfakeKey(...)`, value comparer หรือ value generator ให้ดู `Snowfake.Ef`

## 7. ถ้าจะเพิ่ม database schema ใหม่

1. เพิ่ม entity/mapping
2. เพิ่มหรือแก้ `DbContext`
3. สร้าง migration จาก `Neza.Api`

```powershell
Set-Location Neza.Api
dotnet ef migrations add AddSomething --context NezaWriteDbContext
```

ถ้า database เดิมของคุณยังเป็น schema รุ่น `Guid`:

1. อย่า apply ชุด `Initial*` ใหม่ทับ database เดิมตรง ๆ
2. ให้ recreate database หรือทำ data migration แยกก่อน
3. เพราะ `Neza` ปัจจุบันใช้ `Sfid` เป็น primary key หลักแล้ว

## 8. ถ้าจะเพิ่ม tenant-owned feature

ต้องเช็กอย่างน้อย:

1. entity มี `tenant_id` หรือไม่
2. implement `ITenantOwnedEntity` หรือไม่
3. read/write path tenant-aware หรือไม่
4. ถ้ามี dedicated DB routing ต้องมี mobility plan หรือไม่

## 9. ถ้าระบบพังควร debug จากตรงไหน

### request pipleline

- `Neza.Api/Program.cs`
- `Cephalon.Core/Setup/AddCoreApplications.cs`

### feature logic

- `Neza.Features/...`

### persistence

- `Neza.Infrastructure/...`
- `Cephalon.Core/Infrastructures/...`

### multi-tenancy

- `Cephalon.Core/Setup/SetupMultiTenancy.cs`
- `Cephalon.Core/Infrastructures/TenantResolutionMiddleware.cs`
- `Cephalon.Core/Infrastructures/TenantManagementService.cs`

## 10. mindset ที่ควรใช้เวลาแก้โค้ดใน solution นี้

- คิดเรื่อง reusability ก่อนย้าย code ไป `Neza.*`
- คิดเรื่อง performance และ scale ตั้งแต่ design
- คิดเรื่อง multi-tenancy ถ้า feature เกี่ยวกับ data access หรือ background processing
- คิดเรื่อง `Sfid` และ distributed ID strategy ถ้า feature สร้าง entity ใหม่หรือแตะ key/foreign key
- ถ้าแตะ EF mapping ของ `Sfid` ให้เช็กด้วยว่าควรใช้ helper จาก `Snowfake.Ef` หรือไม่
- คิดเรื่อง docs/config/migrations ไปพร้อมกับ code
- จำให้ชัดว่า test และ benchmark แยกระหว่าง `Cephalon.*` กับ `Neza.*`
