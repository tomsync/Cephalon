# Docs Index

เอกสารใน solution นี้ถูกแยกตามหน้าที่ เพื่อให้ทั้งคนและ AI หาเรื่องที่เกี่ยวข้องได้เร็วขึ้น

## Start Here

- [Getting Started](getting-started.md)
  - คู่มือสำหรับ developer ใหม่ที่เริ่มจากศูนย์
- [AI Handoff](ai-handoff.md)
  - สรุป solution, สิ่งที่ทำไปแล้ว, ข้อตกลงสำคัญ, คำสั่งที่ใช้บ่อย และสิ่งที่ต้องระวัง
- [Architecture](architecture.md)
  - อธิบายโครงสร้าง solution, dependency direction, runtime flow และ topology ของระบบ

## Design And Implementation

- [Design Patterns](design-patterns.md)
  - design patterns และ architecture patterns ที่ implement ไปแล้ว พร้อมเหตุผลและตัวอย่าง
- [Vertical Slice](vertical-slice.md)
  - อธิบายการจัด feature แบบ Vertical Slice และวิธีเพิ่ม slice ใหม่ใน solution นี้
- [Sieve Querying](sieve-querying.md)
  - syntax ของ `filters`, `sorts`, `search`, path แบบ nested/array, group expressions และตัวอย่างสำหรับ frontend/backend
- [Multi-Tenancy](multi-tenancy.md)
  - shared/dedicated database, host resolution, tenant mobility, subdomain/custom domain, และ checklist ตอนเพิ่ม feature ใหม่
- [Warehouse And Stock SaaS Architecture](warehouse-stock-saas-architecture.md)
  - blueprint สำหรับระบบ warehouse, stock, POS, logistics, manufacturing, service, CRM, HR, finance และ calendar แบบ modular SaaS
- [Module Rollout Roadmap](module-rollout-roadmap.md)
  - ลำดับการ implement module ทั้ง suite ว่าควรเริ่มจากอะไรและอะไรควรมาทีหลังตาม dependency และ business value
- [Snowfake](snowfake.md)
  - การใช้งาน `Snowfake.Ix`, `Snowfake.Ef`, distributed ID generator แบบ `Sfid-first`, optional typed IDs, EF Core integration, cluster guidance และ benchmark commands

## Operations

- [Configuration](configuration.md)
  - layout ของ config files, loading order, examples, secret policy และ local HTTPS
- [Database Migrations](database-migrations.md)
  - standard `dotnet ef` workflow, startup migrations, environment resolution และการเพิ่ม `DbContext` ใหม่
- [Performance And Scaling](performance-and-scaling.md)
  - optimization ที่มีอยู่, scaling guidance และข้อควรคิดเวลาเพิ่ม feature
- [Testing](testing.md)
  - อธิบายการแยก test project ระหว่าง shared foundation (`Cephalon.Tests`), sample app (`Neza.Tests`) และ distributed ID library (`Snowfake.Test`)
- [Benchmarks](benchmarks.md)
  - benchmark projects, วิธีรัน, ตัวเลขก่อน-หลัง และการแยก benchmark ระหว่าง `Cephalon.Benchmark`, `Neza.Benchmark` และ `Snowfake.Benchmark`

## Suggested Reading Order

ถ้าเพิ่งเข้ามาใหม่:

1. [Getting Started](getting-started.md)
2. [AI Handoff](ai-handoff.md)
3. [Architecture](architecture.md)
4. [Vertical Slice](vertical-slice.md)
5. [Sieve Querying](sieve-querying.md)
6. [Design Patterns](design-patterns.md)
7. [Configuration](configuration.md)
8. [Multi-Tenancy](multi-tenancy.md)
9. [Snowfake](snowfake.md)

ถ้าจะทำงานด้าน operation/deployment:

1. [Configuration](configuration.md)
2. [Database Migrations](database-migrations.md)
3. [Performance And Scaling](performance-and-scaling.md)
4. [Multi-Tenancy](multi-tenancy.md)
