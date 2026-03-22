# Design Patterns

เอกสารนี้อธิบายทั้ง design patterns และ architecture patterns ที่มีอยู่ใน solution พร้อมเหตุผล, ตัวอย่าง, และวิธีคิดเวลา developer ใหม่จะต่อยอดระบบ

## 1. Architecture Patterns ที่ใช้

### Modular Monolith

แม้จะยังเป็น app เดียว แต่โครงสร้างถูกแยกเป็น modules ชัดเจน เช่น:

- API host
- feature modules
- infrastructure
- entities
- shared foundation

ข้อดี:

- deploy ง่ายกว่า microservices
- transaction ง่าย
- ยังแบ่งความรับผิดชอบชัดและ scale codebase ได้

### Vertical Slice Architecture

ใน `Neza.Features` โค้ดจัดตาม feature ไม่ได้จัดตาม technical folders แบบแยก controller/service/repository อย่างเดียว

ตัวอย่าง slices:

- `Users`
- `Identity`
- `Tenants`

หนึ่ง slice จะรวม request/response/handler/endpoint ของ use case นั้นไว้ใกล้กัน

### Shared Foundation Pattern

solution แยก reusable foundation เป็น:

- `Cephalon.Core`
- `Cephalon.Extensions`

ข้อดี:

- project อื่น reuse ได้
- sample app บางลง
- boundary ระหว่าง infra กับ business ชัดขึ้น

## 2. CQRS

ระบบนี้ใช้ Command Query Responsibility Segregation

### แนวคิด

- query path ใช้อ่านข้อมูล
- command path ใช้เปลี่ยน state
- read กับ write สามารถ optimize คนละแบบได้

### ตัวอย่าง

```csharp
public async Task<UserResponse?> Handle(GetUserByIdQuery query, IUserReadRepository users, CancellationToken ct)
{
    var model = await users.FindAsync(query.id, ct);
    return model is null ? null : UserResponse.From(model);
}
```

```csharp
public async Task<UserResponse> Handle(CreateUserCommand command, IUserWriteRepository users, CancellationToken ct)
{
    ...
}
```

### ทำไมสำคัญ

- read path tune performance ได้โดยไม่กระทบ write path
- เหมาะกับ read/write/outbox topology
- เข้ากับ Wolverine ได้ดี

## 3. Repository Pattern

handlers ไม่คุยกับ EF โดยตรงทุกที่ แต่ใช้ repository abstraction

### ตัวอย่าง

- `IUserReadRepository`
- `IUserWriteRepository`

### ทำไมใช้

- ซ่อน query details
- เปลี่ยน query strategy ได้
- test ง่ายขึ้น
- feature code อ่านง่ายขึ้น

## 4. Unit Of Work

write transaction ถูกควบคุมรวมศูนย์ผ่าน message execution layer ไม่ได้ให้แต่ละ handler เปิด transaction เอง

### แนวคิด

- handler โฟกัส business logic
- transaction / retry / outbox อยู่ใน infrastructure

### ทำไมสำคัญ

- ลด duplicate transaction code
- ทำให้ write + outbox อยู่ในกรอบเดียวกัน

## 5. Outbox Pattern

outbox ถูกใช้เพื่อให้การ commit data กับการส่ง event/message สอดคล้องกัน

### providers ที่รองรับ

- `EfCoreSameDb`
- `EfCoreSeparateDb`
- `RedisStreams`

### ทำไมสำคัญ

- ป้องกันกรณี save สำเร็จแต่ publish ล้มเหลว
- รองรับ retry/background publishing
- รองรับ multi-instance deployment

## 6. Strategy Pattern

behavior หลายอย่างถูกเลือกผ่าน config แทนการ hardcode

### ตัวอย่าง

- database provider
- outbox provider
- cache settings
- security/runtime options

### ตัวอย่าง config

```json
{
  "Databases": {
    "Write": {
      "Provider": "PostgreSql",
      "ConnectionStringName": "WriteDb"
    }
  }
}
```

### ข้อดี

- เปลี่ยน environment ได้โดยไม่แก้ business code
- reuse foundation กับหลาย project ได้

## 7. Template Method Pattern

base classes ใน `DbContext` chain รวมขั้นตอนกลางไว้ แล้วให้ derived contexts เติมเฉพาะที่ต่าง

### ตัวอย่าง

- `CephalonDbContextBase<TContext>`
- `AuditableDbContextBase<TContext>`
- `WriteDbContext`
- `ReadDbContext`

### ทำไมใช้

- รวม provider detection
- รวม tenant filter logic
- รวม audit stamping
- ลด EF boilerplate

## 8. Registry Pattern

registry ถูกใช้ในหลายจุดเพื่อให้ระบบโตได้โดยไม่ต้องแก้ orchestration กลาง

### Migration Registry

```csharp
services.AddEfCoreMigrationTarget<NezaWriteDbContext>("write");
services.AddEfCoreMigrationTarget<NezaReadDbContext>("read");
services.AddEfCoreMigrationTarget<NezaOutboxDbContext>("outbox", ...);
```

### Tenant Data Migration Registry

- `ITenantDataMigrationTarget`
- `ITenantDataPorter`

### ทำไมใช้

- เพิ่ม `DbContext` ใหม่ได้ในอนาคต
- project อื่นใช้ Cephalon แล้ว extend ได้

## 9. Endpoint Definition Pattern

แต่ละ feature endpoint implement `IVersionedEndpoint`

### ตัวอย่าง

```csharp
public sealed class UsersEndpoints : IVersionedEndpoint
{
    public void Map(RouteGroupBuilder versionGroup, int apiVersion)
    {
        ...
    }
}
```

### ทำไมใช้

- auto-discovery ได้
- `Program.cs` ไม่บวม
- เหมาะกับ feature modules จำนวนมาก

## 10. Filter / Decorator Pattern

Minimal API responses ถูกห่อผ่าน endpoint filter

### บทบาท

- wrap response เป็น `ResultModel`
- map exception เป็น JSON response

### ทำไมสำคัญ

- response shape สม่ำเสมอ
- ลด code ซ้ำใน endpoints
- ใช้งานได้จริงกับ Minimal API ซึ่ง MVC filter เก่าไม่ครอบ path นี้

## 11. Hosted Service Pattern

background work เช่น outbox publisher แยกเป็น hosted service

### ทำไมใช้

- publish messages หลัง commit ได้
- tune concurrency/batching ได้
- ทำงานได้ดีใน clustered environment

## 12. Context Propagation Pattern

tenant context ไม่ได้หยุดแค่ request layer แต่ถูกส่งต่อไปยัง:

- `DbContext`
- outbox
- background publishing
- message execution

### ทำไมสำคัญ

- shared / dedicated DB routing ต้องไม่หลุด
- background work ต้องยังรู้ว่าเป็น tenant ไหน

## 13. Options Pattern

settings ถูก bind เป็น strongly typed classes เช่น:

- `MultiTenancySettings`
- `OutboxOptions`
- `JwtSettings`
- `DatabaseMigrationSettings`

ข้อดี:

- config อ่านง่าย
- discoverable
- validate/reuse ง่าย

## 14. Control Plane / Data Plane Separation

นี่เป็น architecture pattern สำคัญของ multi-tenancy

### Control Plane

เก็บ:

- tenant metadata
- tenant domains
- tenant database routes

### Data Plane

เก็บ business data ของ tenant

### ทำไมใช้

- สลับ shared/dedicated ได้
- route ได้ยืดหยุ่น
- ลดการปนกันของ metadata กับ business state

## 15. Audit Trail Base Pattern

`AuditableEntity` เป็น base class reusable สำหรับ entities

### มี fields หลัก

- `created_at`
- `created_by`
- `updated_at`
- `updated_by`
- `deleted_at`
- `deleted_by`

### ทำไมใช้

- standard เดียวกันทั้ง solution
- ลด code ซ้ำ
- ใช้ได้ต่อทั้ง backend และ library อื่น

## 16. Developer ใหม่ควรใช้ patterns เหล่านี้อย่างไร

### ถ้าเพิ่ม endpoint ใหม่

- ทำเป็น `IVersionedEndpoint`
- ใช้ `IMessageExecutor`
- ให้ response เป็น `ResultModel`

### ถ้าเพิ่ม feature read/write ใหม่

- ใช้ CQRS
- ซ่อน persistence ผ่าน repository ถ้า query เริ่มซับซ้อน

### ถ้าเพิ่ม `DbContext` ใหม่

- ใช้ registry pattern
- พิจารณา migration target
- ถ้าเป็น tenant-owned data ให้พิจารณา tenant data migration target

### ถ้าเพิ่ม background processing

- ใช้ hosted service หรือ pattern ที่เทียบเท่า
- คิดเรื่อง tenant context propagation และ graceful shutdown
