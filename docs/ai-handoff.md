# AI Handoff

ไฟล์นี้มีไว้สรุป solution และสิ่งที่คุย/ทำไปแล้ว เพื่อส่งต่อให้ AI ตัวอื่นหรือใช้เป็น context ตอนเริ่มงานรอบใหม่

## One-Page Summary

- solution นี้เป็น .NET 10 modular API template ใช้ `Minimal API + Wolverine`
- shared foundation ถูกแยกเป็น `Cephalon.Core` และ `Cephalon.Extensions`
- sample application คือ `Neza`
- มี reusable distributed ID library ชื่อ `Snowfake.Ix`
- มี EF Core companion project ชื่อ `Snowfake.Ef`
- `Neza` ใช้ `Sfid` ตรง ๆ เป็น primary key หลัก แทน `Guid` และไม่ใช้ `UserId`/`RoleId` wrappers แล้ว
- feature layer ของ `Neza` จัดแบบ Vertical Slice
- persistence แยก `write/read/outbox`
- tests และ benchmarks แยกกันระหว่าง shared foundation (`Cephalon.*`) กับ sample app (`Neza.*`)
- migrations ถูกสั่งจาก `Neza.Api` แต่ใช้ `DbContext` จาก `Neza.Infrastructure`
- config แยก `ConnectionStrings` อยู่ใน `appsettings.{Environment}.json` และ config อื่นอยู่ใน `Neza.Api/Configurations`
- runtime รองรับ cluster/container readiness, graceful shutdown และ reverse proxy
- มี custom Identity, outbox, benchmarks, multi-tenancy, local wildcard HTTPS และ tenant data mobility

## Project Boundaries

### `Cephalon.Core`

เหมาะกับโค้ด reusable ที่ต้องพึ่ง runtime หรือ infrastructure เช่น:

- settings / configuration binding
- startup wiring
- middleware
- logging / health / runtime management
- persistence abstraction
- migrations orchestration
- outbox
- multi-tenancy infrastructure
- reusable API infrastructure

### `Cephalon.Extensions`

เหมาะกับ reusable code ที่ lightweight และ frontend-friendly เช่น:

- helper / utils
- common models
- converters
- extensions methods
- localization
- reusable base classes ที่ไม่ควรผูก runtime มากเกินไป

### `Neza.*`

เก็บ domain-specific code ของ sample app เช่น:

- tenant endpoints
- user/identity feature flows
- project-specific repositories
- composition ของ sample app

## Conventions And AI Rules

- type names ใช้ `PascalCase`
- DTO/entity/request/response members ใช้ `snake_case`
- locals/parameters ใช้ `camelCase`
- private fields ใช้ `_camelCase`
- default API style คือ `Minimal API + Wolverine`
- prefer targeted refactor
- reusable concerns ให้ดันขึ้น `Cephalon.Core` หรือ `Cephalon.Extensions`

## What Has Been Implemented

### Shared Foundation

- base `DbContext` สำหรับหลาย providers
- audit base entity ใน `Cephalon.Extensions`
- config loader และ structured config files
- versioned endpoint auto-registration
- standardized `ResultModel<T>`
- localization service และ JSON converters/extensions
- `Snowfake.Ix` สำหรับ distributed ID generation และ optional typed IDs
- `Snowfake.Ef` สำหรับ EF Core converters, value comparers, property builder extensions และ value generator
- public raw ID type หลักของ `Snowfake.Ix` คือ `Sfid`
- `Neza.Entity` ใช้ `Sfid` โดยตรงใน field อย่าง `id` และ `tenant_id`

### Persistence And Migrations

- `NezaWriteDbContext`
- `NezaReadDbContext`
- `NezaOutboxDbContext`
- `NezaTenantManagementDbContext`
- migration orchestration แบบ register target เพิ่มได้
- standard `dotnet ef migrations add ... --context ...` workflow จาก `Neza.Api`
- startup auto-migrations จาก `Program.cs`
- initial migrations ของ `Neza` ถูก regenerate ใหม่เมื่อวันที่ 17 มีนาคม 2026 หลังเปลี่ยนจาก `Guid` เป็น `Sfid`

### Identity

- custom .NET Identity storage/model naming ตาม convention ของ solution
- tables/columns ไม่ใช้ `AspNet*` default names
- JWT local token issuing
- identity endpoints สำหรับ account + admin management

### Performance And Scaling

- pooled `ReadDbContext`
- `NoTracking` บน read path
- compiled queries ใน hot paths
- outbox batching
- EF bulk `ExecuteUpdateAsync` สำหรับ mark processed
- runtime health/readiness
- graceful shutdown
- cluster-safe outbox behavior
- benchmark projects และตัวเลขก่อน-หลัง

### Test And Benchmark Boundaries

- `Cephalon.Tests` มีไว้สำหรับ `Cephalon.Core` และ `Cephalon.Extensions`
- `Neza.Tests` มีไว้สำหรับ sample app behavior
- `Snowfake.Test` มีไว้สำหรับ `Snowfake.Ix` และ `Snowfake.Ef`
- `Cephalon.Benchmark` มีไว้สำหรับ shared foundation hot paths
- `Neza.Benchmark` มีไว้สำหรับ sample app hot paths
- `Snowfake.Benchmark` มีไว้สำหรับ distributed ID generation hot paths

### Multi-Tenancy

- เปิด/ปิดได้จาก config
- shared DB + dedicated DB
- host-based tenant resolution
- multiple subdomains ต่อ tenant
- custom domains ต่อ tenant
- tenant data mobility shared <-> dedicated
- dedicated DB migrations ตอน switch topology และตอน startup
- tenant context propagation ไปถึง outbox/background execution

### Local Development

- `Local` environment
- `appsettings.Local.json`
- `Configurations/*/Local.json`
- `launchSettings.json` ใช้ `Local`
- local wildcard host ผ่าน `lvh.me`
- HTTPS cert ผ่าน `mkcert`

### Distributed IDs

- `Snowfake.Ix` เป็น distributed ID library ของ solution
- `Sfid` คือ raw ID type หลักของ library
- `Neza` ใช้ `Sfid` ตรง ๆ เป็น entity primary keys และ tenant keys
- typed IDs ยังทำได้ถ้าจำเป็น แต่ไม่ใช่แนวทาง default ของ sample app นี้

## Important Runtime Behaviors

### Environment Resolution

runtime และ design-time tooling ใช้ลำดับนี้:

1. `--environment` หรือ `--env`
2. `DOTNET_ENVIRONMENT`
3. `ASPNETCORE_ENVIRONMENT`
4. fallback เป็น `Development`

### Migration Behavior

ตอน app start:

1. apply shared database migrations ตาม `DatabaseMigrations`
2. apply dedicated tenant database migrations ถ้าเปิด multi-tenancy และเปิด feature นี้
3. เริ่มรับ traffic

### Current ID State

- `Neza` ไม่ใช้ `Guid` เป็น primary key หลักอีกแล้ว
- `Neza` ไม่ใช้ `UserId` และ `RoleId` wrapper แล้ว
- migrations รุ่นปัจจุบัน assume ว่าฐานข้อมูลใหม่ใช้ `Sfid` ตั้งแต่ต้น

### Error Response Behavior

- MVC filter เก่าไม่ใช่ main path สำหรับ Minimal API
- ตอนนี้ Minimal API ใช้ endpoint filter + global exception handler เพื่อคืน `ResultModel` JSON
- มีการแก้ issue `/api/v1/users` ที่เคยพังเมื่อ user ไม่มี `UserProfile`

## Current Config Layout

```text
Neza.Api/
  appsettings.json
  appsettings.Local.json
  appsettings.Development.json
  appsettings.Staging.json
  Configurations/
    Setting.json
    Databases/
      Local.json
      Development.json
      Staging.json
    JWT/
      Local.json
      Development.json
      Staging.json
    MultiTenancy/
      Local.json
      Development.json
      Staging.json
    Security/
      Local.json
      Development.json
      Staging.json
    ...
```

## Commands Used Frequently

### Build And Test

```powershell
dotnet build Cephalon.slnx -m:1 /p:UseSharedCompilation=false
dotnet test Cephalon.slnx -m:1 /p:UseSharedCompilation=false
```

### Snowfake Only

```powershell
dotnet build Snowfake.Ix\Snowfake.ix.csproj -m:1 /p:UseSharedCompilation=false
dotnet build Snowfake.Ef\Snowfake.Ef.csproj -m:1 /p:UseSharedCompilation=false
dotnet test Snowfake.Test\Snowfake.Test.csproj -m:1 /p:UseSharedCompilation=false
dotnet run --project Snowfake.Benchmark\Snowfake.Benchmark.csproj -c Release
```

### Standard Migration Commands

```powershell
Set-Location Neza.Api
dotnet ef migrations add AddSomething --context NezaWriteDbContext
dotnet ef migrations add AddSomething --context NezaReadDbContext
dotnet ef migrations add AddSomething --context NezaOutboxDbContext
```

### Local Run

```powershell
dotnet run --project Neza.Api\Neza.Api.csproj --launch-profile https
```

## Open Caveats

- ถ้ามี production data อยู่ก่อน multi-tenancy migration อาจต้องทำ adoption/data-fix step เพิ่มก่อน apply จริง
- ถ้ามีฐานข้อมูลเก่าที่ schema ยังเป็น `Guid` อยู่ ต้อง recreate DB หรือทำ migration แปลงข้อมูลเองก่อนใช้ schema รุ่น `Sfid`
- dedicated tenant DB routes ต้องกำหนดให้ครบตาม database roles ที่ feature ใช้งาน
- document DB providers ถูกเปิดใน abstraction แล้ว แต่ current relational contexts ยังไม่ใช่ document-specific mapping
- SQLite ยังมีข้อจำกัดบางจุดกับ `DateTimeOffset` ใน benchmark/test paths

## Recommended Prompt For Another AI

copy block นี้ไปคุยต่อได้เลย:

```text
This solution is a .NET 10 modular API template named Cephalon with a sample app named Neza. The default API style is Minimal API + Wolverine. Shared runtime-capable infrastructure belongs in Cephalon.Core. Lightweight reusable helpers, localization, converters, common models, and frontend-friendly utilities belong in Cephalon.Extensions. Business-specific code stays in Neza.*.

Key conventions:
- Type names: PascalCase
- DTO/entity/request/response members: snake_case
- Locals/parameters: camelCase
- Private fields: _camelCase

Important implemented features:
- write/read/outbox db topology
- migrations owned by Neza.Api, DbContexts implemented in Neza.Infrastructure
- config split: ConnectionStrings in appsettings.{Environment}.json, other config in Neza.Api/Configurations
- Snowfake.Ix distributed ID generator with `Sfid` as the default raw ID type, plus a separate Snowfake.Ef project for EF Core integration, tests, and benchmarks
- custom Identity with project naming conventions
- outbox pattern with batching and benchmark coverage
- base DbContext + audit entity
- cluster/container readiness and graceful shutdown
- multi-tenancy with shared DB and dedicated DB, host resolution, custom domains, tenant mobility, dedicated DB startup migrations
- Local environment with api.lvh.me HTTPS via mkcert

When adding new persistence or tenant-owned features, consider performance, scaling, and multi-tenancy. If adding a new DbContext, think about migration target registration, tenant data migration targets, and whether pooled/scoped registration is safe under tenant-aware routing.
```
