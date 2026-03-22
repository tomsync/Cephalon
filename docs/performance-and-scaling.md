# Performance And Scaling

เอกสารนี้อธิบายทั้งการ optimize performance ภายในโค้ด และการออกแบบให้พร้อม scale ที่ระดับ infrastructure

## 1. เป้าหมาย

solution นี้ไม่ได้มอง performance แค่เรื่อง query เร็วขึ้น แต่รวมถึง:

- ลด allocations
- ลด I/O round-trips
- ลด contention ข้าม requests/tenants
- รองรับหลาย instances
- พร้อมสำหรับ cluster/container orchestration
- ปิด feature ที่ไม่ใช้เพื่อลด overhead ได้

## 2. Read path optimizations

สิ่งที่ทำไว้แล้ว:

- `ReadDbContext` ใช้ `QueryTrackingBehavior.NoTracking`
- read repository ใช้ compiled queries กับ hot paths
- read context รองรับ pooled registration เมื่อ topology ปลอดภัย
- query shape เลี่ยง entity materialization ที่ไม่จำเป็น

ตัวอย่าง query shape ที่ lean:

```csharp
dbContext.Set<User>()
    .AsNoTracking()
    .OrderByDescending(user => user.created_at)
    .Select(user => new UserReadModel(
        user.id,
        user.email,
        user.display_name,
        dbContext.Set<UserProfile>()
            .AsNoTracking()
            .Where(profile => profile.user_id == user.id)
            .Select(profile => profile.bio)
            .FirstOrDefault(),
        user.created_at));
```

## 3. Write path optimizations

สิ่งที่ทำไว้แล้ว:

- transaction orchestration รวมศูนย์
- EF execution strategy ถูกใช้อย่างถูกต้อง
- audit stamping ทำที่ base context
- outbox integration อยู่ใน transactional flow

## 4. Outbox optimizations

สิ่งที่มีแล้ว:

- batch publish
- grouped mark processed / failed
- provider-specific optimizations
- PostgreSQL `FOR UPDATE SKIP LOCKED`
- Redis Streams consumer identity ต่อ instance
- tenant-aware outbox publishing

## 5. Benchmark projects

มี benchmark แยกชัด:

- `Cephalon.Benchmark`
- `Neza.Benchmark`

ใช้วัด:

- outbox data path
- user read paths

ตัวเลขที่เคยวัดได้:

- outbox `MarkProcessedAsync`
  - before: `48.37 ms`
  - after: `16.55 ms`
- user read `FindAsync`
  - before: `33.419 us`
  - after: `8.901 us`

## 6. Scale ภายใน codebase

### Registry-based growth

ระบบโตได้โดยไม่แก้ orchestrator หลักทุกครั้ง เพราะใช้ registry กับ:

- migration targets
- tenant data migration targets
- versioned endpoints

### Shared foundations

การแยก `Cephalon.Core` และ `Cephalon.Extensions` ช่วยให้ reusable code ไม่กระจายอยู่ทั่ว solution

### Config-driven features

หลาย capability เปิด/ปิดได้ด้วย config ทำให้ runtime path ปกติยัง lean

## 7. Scale ที่ระดับ infrastructure

### Health probes

มี:

- liveness
- readiness

พร้อมสำหรับ:

- Kubernetes
- container platforms
- load balancer health checks

### Graceful shutdown

readiness ถูกปิดตอน app stopping เพื่อช่วย draining traffic

### Reverse proxy support

รองรับ:

- ingress
- forwarded headers
- service mesh / load balancer scenarios

### Cluster-safe background work

outbox ถูกออกแบบให้ทำงานปลอดภัยขึ้นเมื่อมีหลาย replicas

## 8. Multi-tenancy กับ performance

multi-tenancy มีผลต่อ performance และ scaling มาก

สิ่งที่คิดไว้แล้ว:

- ปิด feature ได้ด้วย config
- tenant registry cache
- tenant-aware scope boundaries
- dedicated DB startup migrations
- หลีกเลี่ยง context reuse ข้าม tenant เมื่อ routing ต้อง tenant-aware

## 9. Checklist เวลาเพิ่ม feature ใหม่

### Query ใหม่

คิดเรื่อง:

- `AsNoTracking`
- projection
- indexes
- compiled query ถ้า hot path
- benchmark/focused tests

### Write ใหม่

คิดเรื่อง:

- transaction boundary
- retry behavior
- outbox
- idempotency
- tenant context propagation

### Background job ใหม่

คิดเรื่อง:

- graceful shutdown
- concurrency limits
- retry policy
- deduplication
- tenant-aware routing

### Tenant-owned feature ใหม่

คิดเรื่อง:

- shared/dedicated topology
- cache keys ต้องมี tenant dimension
- migration target / tenant data migration target

## 10. Known constraints

- SQLite ยังมีข้อจำกัดบางจุดกับ `DateTimeOffset`
- document DB providers มี abstraction แล้ว แต่ยังต้องมี document-specific `DbContext` หากจะใช้งานจริง
- production rollout ที่มี existing data ก่อนเปิด multi-tenancy อาจต้องมี data adoption step เพิ่ม
