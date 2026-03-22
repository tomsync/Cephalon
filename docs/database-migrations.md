# Database Migrations

เอกสารนี้อธิบาย migration workflow ของ solution ตั้งแต่ระดับเริ่มต้นจนถึงกรณีที่ระบบโตและมี `DbContext` เพิ่มขึ้น

## 1. Migration ownership ของ solution นี้

แนวทางปัจจุบันคือ:

- startup project: `Neza.Api`
- migration files: `Neza.Api/Migrations`
- runtime `DbContext`: `Neza.Infrastructure`

ข้อดีของโครงนี้:

- ใช้คำสั่งมาตรฐานของ .NET ได้ง่าย
- environment/config ถูกตัดสินใจจาก host เดียว
- persistence implementation ยังอยู่ใน infrastructure layer

## 2. DbContexts ปัจจุบัน

- `NezaWriteDbContext`
- `NezaReadDbContext`
- `NezaOutboxDbContext`
- `NezaTenantManagementDbContext`

สามตัวแรกมี migration workflow ชัดเจนสำหรับ business/read/outbox data  
ตัว tenant management context เป็น control-plane context ที่ต้องพิจารณาตาม use case ตอนเพิ่ม schema ใหม่

## 3. Standard command ที่ใช้จริง

จากในโฟลเดอร์ `Neza.Api`

```powershell
Set-Location Neza.Api
dotnet ef migrations add AddSomething --context NezaWriteDbContext
dotnet ef migrations add AddSomething --context NezaReadDbContext
dotnet ef migrations add AddSomething --context NezaOutboxDbContext
```

นี่คือ workflow มาตรฐานของ solution นี้

## 4. Design-time config behavior

ตอนสั่ง `dotnet ef`:

- จะโหลด `appsettings.json`
- จะโหลด `appsettings.{Environment}.json`
- จะโหลด `Configurations/*`

ถ้าไม่ระบุ environment จะ default เป็น `Development`

ตัวอย่าง:

```powershell
Set-Location Neza.Api
dotnet ef migrations add AddBillingTables --context NezaWriteDbContext
```

ถ้าต้องการระบุ environment:

```powershell
Set-Location Neza.Api
dotnet ef migrations add AddBillingTables --context NezaWriteDbContext -- --environment Staging
```

## 5. Connection strings มาจากไหน

design-time และ runtime จะอ่าน `ConnectionStrings` จาก `appsettings.{Environment}.json`

ตัวอย่าง:

```json
{
  "ConnectionStrings": {
    "WriteDb": "Host=localhost;Port=5432;Database=neza_write;Username=postgres;Password=1234",
    "ReadDb": "Host=localhost;Port=5432;Database=neza_read;Username=postgres;Password=1234",
    "OutboxDb": "Host=localhost;Port=5432;Database=neza_outbox;Username=postgres;Password=1234"
  }
}
```

## 6. Migration files อยู่ตรงไหน

```text
Neza.Api/
  Migrations/
    *.cs                    // write db migrations ปัจจุบัน
    NezaReadDb/
    NezaOutboxDb/
```

หมายเหตุ:

- write migrations ปัจจุบันอยู่ที่ root ของ `Migrations/`
- read และ outbox แยก folder ตาม context
- ถ้าในอนาคตต้องการจัด `write` เข้า folder แยกด้วย ควรทำให้ consistent กับ design-time settings ก่อน

## 7. Runtime startup migrations

`Program.cs` จะเรียก migration code ตอน startup:

```csharp
if (await app.ApplyDatabaseMigrationsAsync(args))
{
    return;
}

await app.ApplyDedicatedTenantDatabaseMigrationsAsync();
```

ความหมายคือ:

- apply shared database migrations ก่อน
- apply dedicated tenant database migrations ต่อถ้าเปิด multi-tenancy feature ที่เกี่ยวข้อง

## 8. Config สำหรับ startup migrations

ตัวอย่าง:

```json
{
  "DatabaseMigrations": {
    "ApplyOnStartup": true,
    "ExitAfterApply": false,
    "Targets": [ "write", "read", "outbox" ]
  }
}
```

`Targets` เป็น registry-driven model ทำให้เพิ่ม database roles ใหม่ได้ในอนาคต

## 9. Migration registry pattern

ระบบไม่ได้ hardcode แค่ `write/read/outbox` แต่ใช้ migration targets

ตัวอย่าง registration:

```csharp
services.AddDatabaseMigrationOrchestration();
services.AddEfCoreMigrationTarget<NezaWriteDbContext>("write");
services.AddEfCoreMigrationTarget<NezaReadDbContext>("read");
services.AddEfCoreMigrationTarget<NezaOutboxDbContext>("outbox", ...);
```

ข้อดี:

- project โตได้
- เพิ่ม `DbContext` ใหม่โดยไม่ต้องเขียน migrator ใหม่ทั้งหมด

## 10. ถ้าเพิ่ม `DbContext` ใหม่ต้องทำอะไรบ้าง

checklist:

1. สร้าง context ใหม่ใน `Neza.Infrastructure`
2. register ด้วย `AddConfiguredDbContext(...)`
3. register migration target ด้วย `AddEfCoreMigrationTarget<TContext>(...)`
4. ถ้า context นี้เก็บ tenant-owned data ให้พิจารณา `ITenantDataMigrationTarget`
5. ตัดสินใจว่าใช้ pooled หรือ scoped registration
6. เพิ่ม folder สำหรับ migrations ของ context นี้
7. อัปเดต docs

## 11. Multi-tenancy กับ migrations

ถ้าเปิด multi-tenancy:

- shared DB migrations ใช้ flow เดิม
- dedicated DB migrations apply ตอน startup ได้
- tenant switch shared <-> dedicated สามารถ trigger schema/data move ได้

นี่สำคัญมากสำหรับระบบที่ tenant อาจเปลี่ยน tier ในอนาคต

## 12. Current migrations in this solution

สถานะปัจจุบัน ณ วันที่ 17 มีนาคม 2026:

- `Migrations/20260317200809_InitialWriteDb.cs`
- `Migrations/NezaReadDb/20260317200826_InitialReadDb.cs`
- `Migrations/NezaOutboxDb/20260317200842_InitialOutboxDb.cs`

สามไฟล์นี้เป็น initial migrations ชุดใหม่หลัง `Neza` เปลี่ยน primary keys หลักจาก `Guid` มาเป็น `Sfid`

ผลกระทบ:

- schema รุ่นนี้เหมาะกับ database ใหม่
- ถ้ามี database เก่าที่ใช้งาน schema รุ่น `Guid` อยู่ ต้องวางแผน data migration เอง
- ไม่ควรคาดหวังว่า `Initial*` ชุดนี้จะ upgrade database `Guid` เดิมโดยอัตโนมัติ

## 13. สิ่งที่ developer ใหม่ควรจำ

- สั่ง migrations จาก `Neza.Api`
- `ConnectionStrings` มาจาก `appsettings.{Environment}.json`
- ถ้าไม่กำหนด environment จะเป็น `Development`
- startup migrations เปิดได้จาก config
- ถ้ามี `DbContext` ใหม่ ให้คิดเรื่อง migration target และ multi-tenancy ไปพร้อมกัน
- ถ้าคีย์หลักหรือ foreign keys เปลี่ยนชนิด เช่น `Guid` -> `Sfid` ให้คิดเป็น “schema reset / data migration event” ไม่ใช่แค่ migration ปกติ
