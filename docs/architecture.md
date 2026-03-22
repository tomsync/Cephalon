# Architecture

เอกสารนี้เขียนสำหรับ developer ใหม่ที่ยังไม่รู้จัก solution นี้มาก่อน โดยอธิบายตั้งแต่ภาพรวม, บทบาทของแต่ละ project, request flow, data flow, runtime flow และหลักคิดเชิงสถาปัตยกรรมที่ใช้ในระบบ

## 1. Solution นี้คืออะไร

Cephalon เป็น shared foundation สำหรับ .NET APIs ที่ต้องการ:

- `Minimal API + Wolverine`
- CQRS
- reusable runtime infrastructure
- structured configuration
- migrations แบบมาตรฐาน
- identity
- outbox
- performance/scaling readiness
- multi-tenancy

ใน solution นี้มี sample application ชื่อ `Neza` ใช้เป็นตัวอย่างการใช้งาน foundation นี้จริง

## 2. วิธีมอง solution แบบง่ายที่สุด

ถ้ามองแบบ “ชั้น” ให้คิดแบบนี้:

```text
Neza.Api
  -> start app / host / migrations owner

Neza.Features
  -> business use cases / endpoints / handlers

Neza.Infrastructure
  -> database, repositories, identity implementation, runtime composition

Neza.Entity
  -> entities / relational model

Cephalon.Core
  -> runtime-capable shared foundation

Cephalon.Extensions
  -> lightweight reusable helper/model/converter/localization

Snowfake.Ix
  -> distributed ID core library

Snowfake.Ef
  -> EF Core integration for Snowfake
```

## 3. บทบาทของแต่ละ project

### `Cephalon.Core`

เก็บ code reusable ที่ “ต้องพึ่ง runtime” หรือเป็น infrastructure โดยตรง เช่น:

- startup wiring
- middleware
- outbox
- health checks / runtime endpoints
- logging setup
- database registration abstraction
- migration orchestration
- tenant routing / tenant context propagation
- endpoint discovery / versioned endpoints
- exception handling สำหรับ Minimal API

ให้คิดว่า project นี้คือ shared application kernel ฝั่ง runtime

### `Cephalon.Extensions`

เก็บ code reusable ที่ควร lightweight และ reusable ได้แม้ใน frontend หรือ library อื่น เช่น:

- `ResultModel<T>`
- common models
- helpers / utils
- converters
- extensions methods
- localization service
- `AuditableEntity`

ให้คิดว่า project นี้คือ shared utility/model package

### `Snowfake.Ix`

เก็บ distributed ID concerns ที่ไม่ควรติด EF หรือ runtime infrastructure เช่น:

- `Sfid`
- `SnowfakeGenerator`
- parser / decomposition
- typed ID abstractions

ให้คิดว่า project นี้คือ reusable ID kernel

### `Snowfake.Ef`

เก็บ integration ของ `Snowfake.Ix` กับ EF Core เช่น:

- value converters
- value comparers
- property builder extensions
- optional value generator

ให้คิดว่า project นี้คือ persistence adapter ของ Snowfake

### `Neza.Api`

เป็น composition root ของ sample app:

- สร้าง host
- resolve environment
- โหลด config
- เป็น root สำหรับ `dotnet ef`
- เรียก startup migrations
- map API ทั้งหมด

ตัวอย่าง flow จริงจาก `Program.cs`:

```csharp
builder.AddCoreSystem(args);
builder.Services.AddNezaFeatures(builder.Configuration, typeof(Program).Assembly.GetName().Name!);

var app = builder.Build();

if (await app.ApplyDatabaseMigrationsAsync(args))
{
    return;
}

await app.ApplyDedicatedTenantDatabaseMigrationsAsync();

app.UseCoreSystem();
app.MapNezaApi(app.Configuration);
await app.RunAsync();
```

### `Neza.Features`

เก็บ vertical slices ของ business use cases:

- `Users`
- `Identity`
- `Tenants`

feature หนึ่งชุดมักมี:

- requests
- responses
- commands / queries
- handlers
- endpoints
- validators

ข้อดีคือ feature ใหม่เพิ่มได้ง่ายและอ่านเป็นเรื่อง ๆ

### `Neza.Infrastructure`

เก็บ implementation รายละเอียดเชิงเทคนิคของ sample app เช่น:

- repositories
- identity stores / token factory
- persistence registration
- tenant db factory
- tenant data migration targets

### `Neza.Entity`

เก็บ domain entities และ relational shape ของ sample app เช่น:

- `User`
- `UserProfile`
- `Role`
- identity tables ต่าง ๆ

## 4. Dependency Direction

dependency direction หลักควรเป็นแบบนี้:

```text
Neza.Api
  -> Neza.Features
  -> Neza.Infrastructure
  -> Neza.Entity
  -> Cephalon.Core
  -> Cephalon.Extensions

Neza.Features
  -> Neza.Infrastructure
  -> Neza.Entity
  -> Cephalon.Core
  -> Cephalon.Extensions

Neza.Infrastructure
  -> Neza.Entity
  -> Cephalon.Core
  -> Cephalon.Extensions

Cephalon.Core
  -> Cephalon.Extensions

Snowfake.Ef
  -> Snowfake.Ix
```

หลักจำง่าย:

- shared foundation อยู่ล่าง
- sample app อยู่บน
- reusable code ไม่ควรย้อนกลับไปผูกกับ `Neza.*`
- persistence adapters อย่าง `Snowfake.Ef` ควรอยู่ระหว่าง library core กับ consumer ที่ใช้ ORM

## 5. Runtime Request Flow

### HTTP flow ปกติ

1. request เข้า `Neza.Api`
2. middleware ใน `UseCoreSystem()` ทำงาน
3. multi-tenancy middleware resolve tenant จาก host ถ้าเปิด feature
4. endpoint ใน `Neza.Features` รับ request
5. endpoint ส่ง command/query ผ่าน `IMessageExecutor`
6. Wolverine dispatch ไป handler
7. handler ใช้ repository / `DbContext`
8. ถ้าเป็น write flow จะมี transaction + outbox
9. response ถูก wrap เป็น `ResultModel<T>`

### ตัวอย่าง endpoint จริง

```csharp
group.MapGet("/", (IMessageExecutor executor, CancellationToken ct)
        => ListAsync(executor, ct))
    .WithName($"Users_List_V{apiVersion}")
    .Produces(StatusCodes.Status200OK, StatusCodes.Status500InternalServerError);
```

### ตัวอย่าง query handler จริง

```csharp
public async Task<IReadOnlyList<UserResponse>> Handle(ListUsersQuery query, IUserReadRepository users, CancellationToken ct)
{
    var items = await users.ListAsync(ct);
    return items.Select(UserResponse.From).ToArray();
}
```

## 6. Data Architecture

solution นี้แยก logical database roles ออกจากกัน:

- write
- read
- outbox
- tenant control plane

### Write Side

ใช้ `WriteDbContext` / `NezaWriteDbContext`

เหมาะกับ:

- transactional writes
- identity updates
- aggregate changes
- outbox same-db mode

### Read Side

ใช้ `ReadDbContext` / `NezaReadDbContext`

เหมาะกับ:

- projection-friendly queries
- no-tracking reads
- pooled registration เมื่อ topology ปลอดภัย

### Outbox Side

ใช้ `OutboxDbContext` / `NezaOutboxDbContext` เมื่อแยก outbox database ออกจาก write DB

### Tenant Management Side

ใช้ `NezaTenantManagementDbContext` เป็น control-plane context สำหรับ:

- tenants
- tenant domains
- tenant database routes

## 7. Persistence Registration Pattern

`Neza.Infrastructure` เป็นคน register persistence ทั้งหมด โดยใช้ helper ใน `Cephalon.Core`

ตัวอย่าง:

```csharp
services.AddConfiguredDbContext<WriteDbContext, NezaWriteDbContext>(...);
services.AddConfiguredDbContext<ReadDbContext, NezaReadDbContext>(..., DbContextRegistrationMode.Pooled, ...);
services.AddConfiguredDbContext<NezaOutboxDbContext>(...);
```

แนวคิดคือ:

- app-specific registration อยู่ใน `Neza.Infrastructure`
- registration mechanics อยู่ใน `Cephalon.Core`

## 8. Migrations Architecture

แนวทางปัจจุบันคือ:

- migration tooling ใช้ `Neza.Api`
- `DbContext` implementations อยู่ `Neza.Infrastructure`
- migration files อยู่ `Neza.Api/Migrations/*`

ข้อดี:

- ใช้คำสั่งมาตรฐานของ .NET ได้ตรง ๆ
- host เป็นคนตัดสิน config/environment
- persistence ยังไม่ไหลขึ้นไปอยู่ `Api`

## 9. Multi-Tenancy Architecture

multi-tenancy ถูกทำเป็น reusable infrastructure ใน `Cephalon.Core`

### โครงหลัก

- `TenantResolutionMiddleware`
- `ITenantContextAccessor`
- `ITenantRegistryStore`
- `ITenantManagementService`
- `ITenantDataPorter`
- `ITenantDataMigrationTarget`

### control plane vs tenant plane

ให้แยกความคิดแบบนี้:

- control plane: metadata ของ tenant และ routing
- tenant plane: business data ของแต่ละ tenant

### topology ที่รองรับ

- shared database
- dedicated database

### สิ่งสำคัญ

feature code ไม่ควรเขียนแยกสองชุดสำหรับ shared/dedicated แต่ควรปล่อยให้ routing infrastructure จัดการ

## 10. Identity Architecture

identity ใน solution นี้เป็น custom implementation ที่ยังคงใช้ .NET Identity ecosystem แต่ map class/field/table ตาม naming conventions ของ solution

สิ่งที่มีแล้ว:

- custom user / role entities
- custom table names และ column names
- JWT token factory
- account endpoints
- admin management endpoints

## 11. Runtime And Operations Architecture

ระบบถูกเตรียมสำหรับ production-ish environment ในหลายด้าน:

- health endpoints
- readiness / liveness
- graceful shutdown
- reverse proxy support
- cluster-aware outbox behavior
- startup migrations
- dedicated tenant DB startup migrations

## 12. ทำไม architecture นี้เหมาะกับระบบที่โตขึ้น

### โตในเชิง codebase

เพราะ:

- feature แยกเป็น slices
- shared concerns แยกไป `Cephalon.*`
- migration orchestration เป็น registry-based
- endpoint registration เป็น auto-discovery

### โตในเชิง infrastructure

เพราะ:

- read/write/outbox แยก tuning ได้
- health พร้อมสำหรับ container orchestration
- outbox รองรับหลาย instances
- multi-tenancy รองรับ shared และ dedicated DB

## 13. Developer ใหม่ควรเริ่มอ่านจากตรงไหน

แนะนำลำดับนี้:

1. `README.md`
2. `docs/ai-handoff.md`
3. ไฟล์นี้
4. `docs/design-patterns.md`
5. `docs/configuration.md`
6. `docs/database-migrations.md`
7. `docs/multi-tenancy.md`
