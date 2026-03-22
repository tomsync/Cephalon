# Cephalon

Cephalon เป็น .NET 10 solution template สำหรับสร้างระบบ `Minimal API + Wolverine` แบบที่พร้อมโตต่อได้จริง โดยมี sample application ชื่อ `Neza` ใช้เป็นตัวอย่างการประกอบระบบ, persistence, identity, multi-tenancy, outbox, migrations และการจัดเอกสาร/config แบบพร้อมใช้งาน

จุดสำคัญของ solution นี้คือแยก reusable foundation ออกจาก business application ชัดเจน:

- `Cephalon.Core` สำหรับ runtime-capable foundation เช่น config, startup, infrastructure, persistence abstraction, logging, health, outbox, multi-tenancy, migrations orchestration
- `Cephalon.Extensions` สำหรับ lightweight reusable code ที่ไม่ควรติด runtime มากเกินไป เช่น helper, utility, localization, converters, common models และ frontend-friendly code
- `Neza.*` สำหรับ sample business application ที่ใช้ `Cephalon.*` เป็น shared foundation

## Solution Projects

- `Cephalon.Core` shared runtime foundation
- `Cephalon.Extensions` shared reusable helper/extensions/converters/localization
- `Cephalon.Benchmark` benchmark ของ shared foundation และ core infrastructure
- `Cephalon.Tests` tests ของ shared foundation และ reusable runtime behavior
- `Neza.Api` composition root, host, migrations owner
- `Neza.Features` endpoints, handlers, validators, feature modules
- `Neza.Infrastructure` repositories, stores, persistence registration, identity implementation
- `Neza.Entity` entity model และ relational shape
- `Neza.Benchmark` benchmark ของ sample application และ business-facing paths
- `Neza.Tests` tests ของ sample application behavior
- `Snowfake.Ix` distributed ID generator library แบบ Snowflake-style พร้อม `Sfid` และ optional typed IDs
- `Snowfake.Ef` EF Core integration สำหรับ `Snowfake.Ix`
- `Snowfake.Test` tests ของ `Snowfake.Ix` และ `Snowfake.Ef`
- `Snowfake.Benchmark` benchmark ของ `Snowfake.Ix`

## Documentation Map

เริ่มจากไฟล์นี้ถ้าต้อง onboarding คนหรือ AI ใหม่:

- [Getting Started](docs/getting-started.md)
- [Docs Index](docs/index.md)
- [AI Handoff](docs/ai-handoff.md)

เอกสารหลักของ solution:

- [Architecture](docs/architecture.md)
- [Vertical Slice](docs/vertical-slice.md)
- [Design Patterns](docs/design-patterns.md)
- [Configuration](docs/configuration.md)
- [Database Migrations](docs/database-migrations.md)
- [Multi-Tenancy](docs/multi-tenancy.md)
- [Performance And Scaling](docs/performance-and-scaling.md)
- [Snowfake](docs/snowfake.md)
- [Testing](docs/testing.md)
- [Benchmarks](docs/benchmarks.md)

## Quick Start

```powershell
dotnet tool restore
dotnet build Cephalon.slnx -m:1 /p:UseSharedCompilation=false
dotnet test Cephalon.slnx -m:1 /p:UseSharedCompilation=false
dotnet run --project Neza.Api\Neza.Api.csproj --launch-profile https
```

ถ้าต้องการรันแยกตามขอบเขต:

```powershell
dotnet test Cephalon.Tests\Cephalon.Tests.csproj -m:1 /p:UseSharedCompilation=false
dotnet test Neza.Tests\Neza.Tests.csproj -m:1 /p:UseSharedCompilation=false
dotnet test Snowfake.Test\Snowfake.Test.csproj -m:1 /p:UseSharedCompilation=false
```

local profile ปัจจุบันใช้ `ASPNETCORE_ENVIRONMENT=Local` และรองรับ `api.lvh.me`

```text
https://api.lvh.me:7224/scalar
https://api.lvh.me:7224/api/v1/users
```

## Snowfake At A Glance

solution นี้มี distributed ID stack แยกเป็น 2 ชั้น:

- `Snowfake.Ix`
  - core library สำหรับ `Sfid`, generator, parser และ typed ID abstractions
- `Snowfake.Ef`
  - EF Core integration layer สำหรับ converters, comparers, property builder extensions และ value generator

แนวทางเลือกใช้แบบสั้นที่สุด:

- ถ้าต้องการแค่ generate/parse IDs ให้ reference `Snowfake.Ix`
- ถ้าต้อง map `Sfid` หรือ typed IDs เข้ากับ EF Core ให้เพิ่ม `Snowfake.Ef`

เอกสารเต็มอยู่ที่ [Snowfake](docs/snowfake.md)

## Standard Migration Workflow

ใช้ standard command ของ .NET จากในโฟลเดอร์ `Neza.Api`

```powershell
Set-Location Neza.Api
dotnet ef migrations add AddSomething --context NezaWriteDbContext
dotnet ef migrations add AddSomething --context NezaReadDbContext
dotnet ef migrations add AddSomething --context NezaOutboxDbContext
```

ถ้าไม่ระบุ environment จะ default เป็น `Development` สำหรับ design-time tooling

```powershell
Set-Location Neza.Api
dotnet ef migrations add AddSomething --context NezaWriteDbContext -- --environment Staging
```

runtime ของ app จะ apply migrations ตอน startup ได้เองตาม `DatabaseMigrations`

หมายเหตุสำคัญ:

- ตั้งแต่วันที่ 17 มีนาคม 2026 `Neza` เปลี่ยน primary keys หลักจาก `Guid` มาเป็น `Sfid`
- ถ้ามีฐานข้อมูลเก่าที่สร้างจาก schema รุ่น `Guid` อยู่แล้ว ไม่ควร apply ชุด `Initial*` ใหม่ทับตรง ๆ
- แนวทางที่ปลอดภัยคือ recreate database ใหม่ หรือทำ data migration แยกสำหรับแปลงข้อมูลเก่า

## Configuration Policy

- `ConnectionStrings` อยู่ใน `Neza.Api/appsettings.{Environment}.json`
- config หมวดอื่นอยู่ใน `Neza.Api/Configurations`
- ห้ามเก็บ secret จริงใน `Configurations`
- secret จริงให้ส่งผ่าน environment variables, user secrets หรือ platform secret manager

ตัวอย่าง:

```powershell
$env:ASPNETCORE_ENVIRONMENT="Local"
$env:Jwt__Key="replace-with-a-real-key"
```

## Local HTTPS And Wildcard Domain

solution นี้รองรับ local host-based routing ผ่าน `lvh.me`

```powershell
.\ext\mkcert.exe -install
.\ext\mkcert.exe "*.lvh.me" lvh.me
dotnet run --project Neza.Api\Neza.Api.csproj --launch-profile https
```

ตัวอย่าง Kestrel config ปัจจุบันอยู่ที่ `Neza.Api/Configurations/Security/Local.json`

```json
{
  "Kestrel": {
    "Certificates": {
      "Default": {
        "Path": "../ext/_wildcard.lvh.me+1.pem",
        "KeyPath": "../ext/_wildcard.lvh.me+1-key.pem"
      }
    }
  }
}
```

## What Is Already Implemented

- custom Identity แบบใช้ naming conventions ของ solution
- write/read/outbox db topology
- migration orchestration แบบ register target เพิ่มได้
- base `DbContext` และ audit base entity
- config loader แบบแยก `appsettings.*` กับ `Configurations/*`
- health, readiness, graceful shutdown, reverse proxy support
- performance improvements พร้อม benchmark projects ที่แยกระหว่าง shared foundation กับ sample app
- distributed ID strategy แบบ `Sfid-first` ใน `Neza` และ `Snowfake.Ix` สำหรับ reusable ID generation
- multi-tenancy แบบ shared DB และ dedicated DB พร้อม tenant data mobility
- local wildcard domain และ HTTPS สำหรับ `api.lvh.me`

ถ้าต้องการสรุปแบบส่งต่อให้ AI ตัวอื่นโดยตรง ให้ดู [AI Handoff](docs/ai-handoff.md)
