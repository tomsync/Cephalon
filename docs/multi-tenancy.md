# Multi-Tenancy

เอกสารนี้อธิบาย multi-tenancy ของ solution ตั้งแต่แนวคิดพื้นฐานไปจนถึงวิธีต่อยอด feature ใหม่อย่างปลอดภัย

## 1. Multi-tenancy ใน solution นี้หมายถึงอะไร

ระบบนี้รองรับการให้หลาย tenant ใช้ platform เดียวกัน โดย tenant แต่ละรายอาจอยู่ใน topology ที่ต่างกัน:

- shared database
- dedicated database

และ tenant สามารถย้ายจาก topology หนึ่งไปอีก topology หนึ่งได้ในอนาคต

## 2. เป้าหมายของการออกแบบ

multi-tenancy ถูกออกแบบให้:

- เปิด/ปิดได้ด้วย config
- ไม่เพิ่ม overhead ถ้ายังไม่ใช้
- รองรับหลาย subdomains และ custom domains
- รองรับ shared DB และ dedicated DB
- รองรับ tenant mobility shared <-> dedicated
- รองรับ project ที่จะมี `DbContext` เพิ่มขึ้นเรื่อย ๆ
- รองรับ cluster/container deployments

## 3. คำศัพท์สำคัญ

### Tenant

หน่วยลูกค้าหรือองค์กรที่ใช้งานระบบ

### Control Plane

ส่วนที่เก็บ metadata ของ tenant เช่น:

- tenant information
- tenant domains
- tenant database routes
- deployment mode

### Data Plane

ข้อมูล business ของ tenant จริง ๆ เช่น users, profiles, outbox rows และ data อื่น ๆ ที่เป็น tenant-owned

### Shared Database

tenant หลายรายอยู่ใน DB ชุดเดียวกันและแยก data ด้วย `tenant_id`

### Dedicated Database

tenant มี database route ของตัวเองแยกตาม role เช่น `write`, `read`, `outbox`

## 4. สิ่งที่รองรับแล้ว

- `MultiTenancy:Enabled`
- host-based tenant resolution
- control-plane hosts
- system subdomains
- custom domains
- shared database tenants
- dedicated database tenants
- tenant registry
- tenant data mobility
- dedicated database startup migrations

## 5. ตัวอย่าง config จริง

จาก `Configurations/MultiTenancy/Local.json`

```json
{
  "MultiTenancy": {
    "Enabled": true,
    "ResolveFromHost": true,
    "RejectUnknownHosts": false,
    "AutoMigrateDedicatedDatabasesOnSwitch": true,
    "ApplyDedicatedDatabaseMigrationsOnStartup": true,
    "CacheTtlSeconds": 60,
    "ControlPlaneHosts": [ "localhost", "api.lvh.me", "127.0.0.1" ],
    "SystemBaseDomains": [ "lvh.me" ]
  }
}
```

### อธิบาย fields สำคัญ

- `Enabled` เปิด/ปิด multi-tenancy ทั้งก้อน
- `ResolveFromHost` ใช้ host ในการ resolve tenant
- `RejectUnknownHosts` ถ้าต้องการ strict host validation
- `ControlPlaneHosts` ใช้ระบุ host กลางของ platform
- `SystemBaseDomains` ใช้ compose wildcard subdomains
- `AutoMigrateDedicatedDatabasesOnSwitch` ใช้ตอน tenant switch topology
- `ApplyDedicatedDatabaseMigrationsOnStartup` ใช้ rollout schema ไปยัง dedicated DBs ตอน app start

## 6. Host resolution ทำงานอย่างไร

### Control Plane Host

เช่น:

```text
https://api.lvh.me:7224
```

host นี้ใช้สำหรับ platform API กลาง เช่น provision tenant หรือจัดการ topology

### System Subdomain

เช่น:

```text
https://acme.lvh.me:7224
```

tenant ถูก resolve จาก `acme` + `lvh.me`

### Custom Domain

เช่น:

```text
https://app.acme-example.com
```

ระบบจะ lookup tenant registry เพื่อ map host นี้กลับไปหา tenant owner

## 7. Shared Database vs Dedicated Database

### Shared Database

เหมาะกับ:

- tier เริ่มต้น
- tenant จำนวนมาก
- cost efficiency

ลักษณะ:

- ใช้ DB ชุดหลักของ app
- แยกข้อมูลด้วย `tenant_id`
- ใช้ query filters + tenant context

### Dedicated Database

เหมาะกับ:

- premium tier
- isolation/compliance
- workload หนัก

ลักษณะ:

- tenant มี routes ของตัวเองแยกตาม database role
- app route การเชื่อมต่อจาก tenant context

## 8. Tenant provisioning example

ตัวอย่าง payload สำหรับสร้าง tenant:

```json
{
  "name": "Acme Co",
  "slug": "acme",
  "owner_user_id": "b9df7a7b-6a36-4e60-ae49-4fda2bbf1a7b",
  "tier": "pro",
  "deployment_mode": "DedicatedDatabase",
  "subdomains": [ "acme", "app-acme" ],
  "custom_domains": [ "app.acme-example.com" ],
  "database_routes": [
    {
      "database_role": "write",
      "provider": "PostgreSql",
      "connection_string_name": null,
      "connection_string": "Host=postgres;Database=acme_write;Username=app;Password=secret",
      "database_name": "acme_write",
      "enabled": true
    },
    {
      "database_role": "read",
      "provider": "PostgreSql",
      "connection_string_name": null,
      "connection_string": "Host=postgres;Database=acme_read;Username=app;Password=secret",
      "database_name": "acme_read",
      "enabled": true
    }
  ]
}
```

## 9. Tenant mobility

หนึ่งใน requirement สำคัญของ solution นี้คือ tenant ต้องย้าย shared <-> dedicated ได้

### Shared -> Dedicated

ใช้เมื่อ:

- tenant โตขึ้น
- อัปเกรด tier
- ต้องการ isolation มากขึ้น

flow แนวคิด:

1. สร้าง database routes สำหรับ tenant
2. apply schema ไปยัง dedicated DBs
3. copy tenant-owned data จาก shared ไป dedicated
4. switch routing ของ tenant

### Dedicated -> Shared

ใช้เมื่อ:

- tenant downgrade
- ลดค่าใช้จ่าย
- ย้ายกลับไปใช้ shared platform DB

flow แนวคิด:

1. copy tenant-owned data กลับ shared DB
2. validate data
3. switch routing กลับ shared

## 10. Components สำคัญ

### Tenant Resolution

- `TenantResolutionMiddleware`
- `ITenantContextAccessor`

### Registry / Management

- `ITenantRegistryStore`
- `ITenantManagementService`

### Data Movement

- `ITenantDataPorter`
- `ITenantDataMigrationTarget`

## 11. ถ้าเพิ่ม feature tenant-owned ใหม่ต้องทำอะไร

checklist สำคัญ:

1. entity ควร implement `ITenantOwnedEntity`
2. mapping ต้องมี `tenant_id`
3. read/write/outbox flows ต้อง tenant-aware
4. ถ้าเพิ่ม `DbContext` ใหม่และเก็บ tenant-owned data ให้พิจารณา `ITenantDataMigrationTarget`
5. อย่าทำ cache key แบบไม่รวม tenant dimension
6. background work ต้อง propagate tenant context
7. อย่าพึ่ง host-based resolution อย่างเดียวเมื่อออกจาก HTTP request thread

## 12. Performance และ scaling มุมของ multi-tenancy

multi-tenancy มีผลต่อ performance โดยตรง:

- เพิ่ม routing overhead
- เพิ่ม cache key cardinality
- เพิ่ม connection routing complexity
- เพิ่ม operational complexity ตอน scale

สิ่งที่ทำไว้แล้ว:

- ปิด feature ได้ด้วย config
- tenant registry cache
- tenant-aware outbox scopes
- dedicated DB startup migrations

## 13. Operational notes

- dedicated DB routes ควรถูก normalize ด้วย database roles เดียวกันทุก project
- production ควรมี monitoring เรื่อง tenant resolution failures
- custom domains ต้องมี DNS/certificate management process จริงนอก app logic
- topology changes ควรคิดเรื่อง readiness และ background processing เสมอ

## 14. Local development

สำหรับ local multi-tenant testing:

```text
https://api.lvh.me:7224
https://acme.lvh.me:7224
```

ถ้าจะให้ HTTPS ไม่ error ต้องใช้ `mkcert` และตั้งค่า cert ใน `Configurations/Security/Local.json`
