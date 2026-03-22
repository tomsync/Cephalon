# Snowfake

`Snowfake.Ix` เป็น library สำหรับสร้าง 64-bit distributed identifiers แบบอ้างอิงแนวคิด Twitter Snowflake โดยออกแบบให้ใช้ได้ทั้งกับ service เดี่ยว, ระบบที่รันหลาย instance, และระบบที่ต้องการใช้ `Sfid` ตรง ๆ หรือ typed ID สำหรับ domain model

โปรเจ็กต์ที่เกี่ยวข้อง:

- `Snowfake.Ix`
  - library หลักสำหรับ generator, `Sfid`, parser, options และ abstractions
- `Snowfake.Ef`
  - EF Core integration แยก project เพื่อไม่ให้ core generator ติด EF dependency
- `Snowfake.Test`
  - unit tests ของทั้ง generator และ EF integration
- `Snowfake.Benchmark`
  - benchmark สำหรับวัด throughput ของ generator

## Quick Decision Guide

ใช้ guide นี้เวลาตัดสินใจเร็ว ๆ:

- ต้องการแค่ generate IDs หรือ parse IDs
  - ใช้ `Snowfake.Ix`
- ต้องการ map `Sfid` เข้า EF Core
  - ใช้ `Snowfake.Ix` + `Snowfake.Ef`
- ต้องการทดสอบ converter/property builder/value generator
  - ใช้ `Snowfake.Test`
- ต้องการวัด throughput ของ generator
  - ใช้ `Snowfake.Benchmark`

## Reference Guide

ถ้าต้องการแค่ distributed ID generation, `Sfid`, parser และ typed ID abstractions:

```xml
<ItemGroup>
  <ProjectReference Include="..\Snowfake.Ix\Snowfake.ix.csproj" />
</ItemGroup>
```

ถ้าต้องใช้ EF Core converters, property builder extensions หรือ value generator เพิ่ม:

```xml
<ItemGroup>
  <ProjectReference Include="..\Snowfake.Ix\Snowfake.ix.csproj" />
  <ProjectReference Include="..\Snowfake.Ef\Snowfake.Ef.csproj" />
</ItemGroup>
```

แนวคิดคือ:

- `Snowfake.Ix` เป็น core library
- `Snowfake.Ef` เป็น optional integration layer
- application ที่ไม่ใช้ EF ไม่ควรต้องแบก EF dependency ไปด้วย

## Project Responsibilities

```text
Snowfake.Ix
  -> Sfid, generator, parser, typed ID abstractions

Snowfake.Ef
  -> EF Core converters, comparers, property builder extensions, value generator

Snowfake.Test
  -> tests ของทั้ง core และ EF integration

Snowfake.Benchmark
  -> benchmarks ของ generator hot paths
```

## What It Solves

`Snowfake` เหมาะกับงานที่ต้องการ:

- สร้าง ID ได้โดยไม่ต้อง round-trip ไปหา database ก่อน
- ลด contention ของ auto-increment key ในระบบที่ scale ออกหลายเครื่อง
- ใช้ `Sfid` ตรง ๆ ใน model ที่ต้องการความเรียบง่าย
- หรือใช้ typed ID ใน domain model เช่น `OrderId`, `InvoiceId`
- เก็บค่าใน database เป็น `bigint` หรือ `string` ตามข้อจำกัดของ provider
- ถอดค่า ID กลับมาเพื่อดู `timestamp`, `datacenter`, `worker`, `sequence`

## Current Public Naming

ชื่อสำคัญที่ควรรู้ในปัจจุบัน:

- ชื่อ library ยังเป็น `Snowfake.Ix`
- raw distributed ID type หลักคือ `Sfid`
- helper classes หลักปัจจุบันใช้ชื่อ `Sfid*` เช่น `SfidGenerator`, `SfidParser`, `SfidOptions`

สรุปง่าย ๆ:

- ถ้าจะประกาศ field ใน entity ใช้ `Sfid`
- ถ้าจะสร้าง generator หรือใช้ helper ยังคงใช้ API ชื่อ `Snowfake*`
- ถ้าจะใช้ EF Core mapping helpers ให้ reference `Snowfake.Ef` เพิ่ม

## ID Layout

layout มาตรฐานยังอิงรูปแบบเดียวกับ Twitter Snowflake:

- `41` bits สำหรับ timestamp
- `5` bits สำหรับ datacenter
- `5` bits สำหรับ worker
- `12` bits สำหรับ sequence ภายใน millisecond เดียวกัน

แต่ตอนนี้ `Snowfake` รองรับ expanded worker layout ได้ด้วยผ่าน `WorkerCapacity`

- ถ้า `WorkerCapacity <= 32` จะใช้ layout มาตรฐานเดิม
- ถ้า `WorkerCapacity > 32` ระบบจะยืมบิตจาก `sequence` มาเพิ่ม worker space
- `DatacenterId` ยังใช้ `5` bits เท่าเดิม
- จำนวนบิตของ `worker + sequence` รวมกันยังคงเป็น `17` bits

ค่า default สำคัญ:

- custom epoch: `2010-11-04T01:42:54.657Z`
- datacenter สูงสุด: `31`
- worker สูงสุดใน standard layout: `31`
- worker สูงสุดใน expanded layout: `131071`
- sequence สูงสุดต่อ millisecond ใน standard layout: `4095`

ดู implementation ที่ [SfidDefaults.cs](/d:/SaaS/Cephalon/Snowfake.Ix/SfidDefaults.cs)

### WorkerCapacity Tradeoff

ถ้าต้องการขยาย worker space ใน datacenter เดียว ให้ตั้ง `WorkerCapacity` ให้เหมือนกันทุก node ที่อยู่ใน ID space เดียวกัน

ตัวอย่าง tradeoff ที่พบบ่อย:

| WorkerCapacity | Max WorkerId | Sequence Bits ที่เหลือ | IDs/ms/worker โดยประมาณ |
| -------------- | ------------ | ------------------------------ | -------------------------------- |
| `32`         | `31`       | `12`                         | `4096`                         |
| `1024`       | `1023`     | `7`                          | `128`                          |
| `2048`       | `2047`     | `6`                          | `64`                           |
| `4096`       | `4095`     | `5`                          | `32`                           |
| `131072`     | `131071`   | `0`                          | `1`                            |

ถ้า cluster เดียวกันใช้ `WorkerCapacity` ไม่ตรงกัน การ decompose ID และ throughput expectation จะไม่ตรงกัน ดังนั้นควรถือว่าเป็น layout-level config ไม่ใช่ per-node tweak

## Quick Start

สร้าง generator สำหรับ node ปัจจุบัน:

```csharp
using Snowfake.Ix;

var generator = new SfidGenerator(
    new SfidOptions
    {
        DatacenterId = 1,
        WorkerId = 7,
        ClockRegressionTolerance = TimeSpan.FromMilliseconds(2),
    });

var id = generator.NextId();
```

ถ้าจะใช้ใน application จริง แนะนำให้ register `SfidGenerator` เป็น singleton ต่อหนึ่ง process และผูก `DatacenterId` / `WorkerId` จาก config ของ instance นั้น

ถ้าต้องการ raw `long`:

```csharp
long orderId = generator.NextId();
```

ถ้าใช้กับ .NET DI ปัจจุบัน `Snowfake.Ix` มี extension ให้แล้ว:

```csharp
builder.Services.AddSnowfake(builder.Configuration, builder.Environment);
```

ถ้าไม่ได้ใช้ `IHostEnvironment` สามารถส่งชื่อ app/instance เองได้:

```csharp
services.AddSnowfake(configuration, "orders-api", "orders-api-01");
```

หรือ bootstrap จาก code ตรง ๆ:

```csharp
services.AddSnowfake(options =>
{
    options.DatacenterId = 1;
    options.WorkerId = 7;
    options.WorkerCapacity = 32;
});
```

ถ้าต้องการใช้ raw type มาตรฐานของ library:

```csharp
using Snowfake.Ix;

Sfid userId = generator.Next<Sfid>();
```

ถ้าต้องการ generate แบบ static จาก process-wide runtime:

```csharp
using Snowfake.Ix;

Sfid userId = Sfid.Generate();
```

`Sfid.Generate()` จะใช้ generator จาก `SfidRuntime.Current`

- ถ้า application เรียก `builder.Services.AddSnowfake(builder.Configuration, builder.Environment)` ตอน startup จะ bootstrap runtime จาก config ของ app
- ถ้าไม่ได้ bootstrap อะไรมาก่อน runtime จะสร้าง default generator แบบ lazy โดยใช้ `DatacenterId=0` และ `WorkerId=0`
- default runtime เหมาะกับ local dev, test, หรือ process เดี่ยวเท่านั้น ไม่เหมาะกับ multi-instance production

ถ้าต้องการ strongly typed ID เพิ่มเอง:

```csharp
using Snowfake.Ix;
using Snowfake.Ix.Abstractions;

public readonly record struct OrderId(long Value) : ISfid<OrderId>
{
    public static OrderId FromInt64(long value)
        => new(value);
}

var typedId = generator.Next<OrderId>();
```

ดู interface ที่ [ISfid.cs](/d:/SaaS/Cephalon/Snowfake.Ix/Abstractions/ISfid.cs), generator ที่ [SfidGenerator.cs](/d:/SaaS/Cephalon/Snowfake.Ix/SfidGenerator.cs), และ runtime ที่ [SfidRuntime.cs](/d:/SaaS/Cephalon/Snowfake.Ix/SfidRuntime.cs)

## Sfid First

สำหรับ project ที่ไม่ต้องการ wrapper แยกต่อ entity สามารถใช้ `Sfid` ได้ตรง ๆ:

```csharp
public sealed class User
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
}
```

แนวทางนี้เป็นรูปแบบที่ `Neza` ใช้อยู่ตอนนี้ เพราะลด boilerplate และยังคงได้ข้อดีของ distributed 64-bit ids

ตัวอย่างจาก `Neza`:

```csharp
public class User
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
    public string email { get; set; } = default!;
}
```

และเวลารับ route parameter แบบ Minimal API:

```csharp
group.MapGet("/{id:long}", async (long id, IMessageExecutor executor, CancellationToken ct) =>
{
    return await executor.InvokeAsync<UserResponse?>(
        new GetUserByIdQuery(Sfid.FromInt64(id)),
        ct);
});
```

## Optional Typed ID Pattern

ถ้าระบบต้องการ type safety สูงขึ้น สามารถสร้าง typed ID แยกตาม aggregate หรือ entity:

```csharp
public readonly record struct UserId(long Value) : ISfid<UserId>
{
    public static UserId FromInt64(long value)
        => new(value);
}

public readonly record struct InvoiceId(long Value) : ISfid<InvoiceId>
{
    public static InvoiceId FromInt64(long value)
        => new(value);
}
```

ข้อดีของ pattern นี้:

- ลดการส่ง `long` ผิดความหมายข้าม bounded context
- อ่าน code ง่ายขึ้นว่าค่านั้นคือ ID ของอะไร
- ทำ converter/mapping กับ EF Core ได้แบบ generic

## Parsing And Decomposing

แปลงกลับจาก `long` หรือ `string`:

```csharp
using Snowfake.Ix;

var sfid = SfidParser.FromInt64<Sfid>(123456789012345678);
var orderId = SfidParser.FromInt64<OrderId>(123456789012345678);
var orderIdFromString = SfidParser.Parse<OrderId>("123456789012345678");

if (SfidParser.TryParse<OrderId>("123456789012345678", out var parsed))
{
    Console.WriteLine(parsed.Value);
}
```

ถอดดูข้อมูลที่ encode อยู่ใน ID:

```csharp
var rawId = generator.NextId();
var parts = generator.Decompose(rawId);

Console.WriteLine(parts.Timestamp);
Console.WriteLine(parts.DatacenterId);
Console.WriteLine(parts.WorkerId);
Console.WriteLine(parts.Sequence);
```

หมายเหตุ:

- `parts.WorkerId` อาจมากกว่า `31` ได้ถ้าใช้ expanded worker layout
- `parts.Sequence` อาจมีช่วงค่าลดลงถ้า `WorkerCapacity` มากกว่า `32`

ดู parser ที่ [SfidParser.cs](/d:/SaaS/Cephalon/Snowfake.Ix/SfidParser.cs) และ parts model ที่ [SfidParts.cs](/d:/SaaS/Cephalon/Snowfake.Ix/SfidParts.cs)

## Migration Note

ถ้าระบบเดิมใช้ `Guid` แล้วกำลังย้ายมา `Sfid`:

1. เปลี่ยน entity fields และ foreign keys ให้เป็น `Sfid`
2. เปลี่ยน request/route contracts ฝั่ง API ให้รับ `long` หรือ `string` แล้วค่อย parse เป็น `Sfid`
3. regenerate migrations หรือทำ data migration แยกตามสถานะข้อมูลจริง

ใน `Neza` ปัจจุบันเลือกแนวทาง “regenerate initial migrations ใหม่” สำหรับ schema รุ่น `Sfid`

## Cluster Guidance

สิ่งสำคัญที่สุดของ Snowflake-style generator คือแต่ละ node ต้องมี `(DatacenterId, WorkerId)` ไม่ซ้ำกันในเวลาที่รันพร้อมกัน

ข้อจำกัดของ layout ปัจจุบัน:

- `DatacenterId` ใช้ได้ `0..31`
- `WorkerId` ใช้ได้ `0..31` ใน standard layout
- ถ้าตั้ง `WorkerCapacity > 32` จะขยาย `WorkerId` ได้สูงสุด `131071`
- แบบ standard รองรับได้สูงสุด `32` workers ต่อ datacenter
- แบบ expanded รองรับได้สูงสุด `131072` workers ต่อ datacenter แต่ throughput ต่อ worker จะลดลงตาม `WorkerCapacity`
- ถ้าไม่ fix `DatacenterId` และปล่อยให้ระบบ auto ทั้งคู่ จะใช้ได้สูงสุด `1024` node slots จาก `32 x 32`

ตัวอย่าง topology:

- `DatacenterId=1, WorkerId=1` สำหรับ `api-01`
- `DatacenterId=1, WorkerId=2` สำหรับ `api-02`
- `DatacenterId=1, WorkerId=3` สำหรับ `api-03`

ถ้ามีหลาย cluster หรือหลาย region:

- ให้แบ่ง `DatacenterId` ตาม region หรือ cluster
- ให้แบ่ง `WorkerId` ตาม replica หรือ instance ภายใน cluster นั้น

การ bootstrap ตอนเรียก `builder.Services.AddSnowfake(builder.Configuration, builder.Environment)`:

- อ่าน `Snowfake` section ไปเป็น `SnowfakeSettings`
- อ่าน `Snowfake:InstanceId` ถ้ามี
- ถ้าไม่มี `Snowfake:InstanceId` จะ fallback ไปดู `ServiceRuntime:InstanceId`
- ถ้าไม่ตั้งทั้ง `Snowfake:DatacenterId` และ `Snowfake:WorkerId` ระบบจะ hash จาก `(ApplicationName, InstanceId)` ไปเป็น `1024` node slots แล้วแยกกลับเป็นคู่ `DatacenterId + WorkerId`
- ถ้าตั้ง `Snowfake:DatacenterId` แต่ไม่ตั้ง `Snowfake:WorkerId` ระบบจะ derive `WorkerId` จาก `InstanceId` และ default `WorkerCapacity=1024`
- ถ้าต้องการมากกว่า `1024` workers ใน datacenter เดียว สามารถตั้ง `Snowfake:WorkerCapacity` ได้สูงสุด `131072`
- ถ้าตั้งมาแค่ตัวใดตัวหนึ่งในกรณีอื่น ระบบจะ derive เฉพาะตัวที่ยังไม่ถูกตั้ง

สรุปเชิงปฏิบัติ:

- ถ้า register `AddSnowfake()` แล้วไม่ตั้งค่าอะไรเลย ระบบยังพอทำงานได้
- และ auto mode แบบนี้รองรับได้สูงสุด `1024` slots ตาม layout ปัจจุบัน
- ถ้า fix `DatacenterId` ไว้และปล่อย `WorkerId` เป็น auto ตอนนี้ default จะขยายเป็น `1024` workers ใน datacenter นั้น
- แต่ใน production ที่เป็น cluster หรือ auto scaling การปล่อยให้ระบบ hash หา slot เองยังเป็นแค่ convenience fallback ไม่ใช่ hard guarantee
- ถ้าต้องการความชัวร์จริง ให้ infra แจก `DatacenterId` และ `WorkerId` แบบ explicit หรือใช้ allocator กลาง
- ถ้าใช้ expanded worker layout ให้ทุก instance ใน ID space เดียวกันใช้ `WorkerCapacity` ค่าเดียวกัน

### Allocation Modes At A Glance

สรุป behavior ที่สำคัญแบบเร็วที่สุด:

| Mode                                                               | DatacenterId  | WorkerId      | Capacity                                                                                                            | Guarantee                                               | เหมาะกับ                                                                                                 |
| ------------------------------------------------------------------ | ------------- | ------------- | ------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| `Sfid.Generate()` โดยไม่เรียก `AddSnowfake()`       | default `0` | default `0` | `1` process                                                                                                       | deterministic ใน process เดียว                   | local dev, test, tools                                                                                           |
| `AddSnowfake()` + ไม่ตั้งทั้งสองค่า             | auto          | auto          | สูงสุด `1024` slots                                                                                         | best effort จาก hash                                 | fallback สำหรับ multi-instance ที่ยังไม่มี allocator                                            |
| `AddSnowfake()` + ตั้ง `DatacenterId` อย่างเดียว | fixed         | auto          | default `1024`, ตั้งได้สูงสุด `131072` workers ต่อ datacenter                                   | best effort ถ้า derive จาก hash                   | cluster ที่อยากตรึง datacenter และขยาย worker space โดยใช้ config ชุดเดียวกัน |
| `AddSnowfake()` + ตั้ง `WorkerId` อย่างเดียว     | auto          | fixed         | สูงสุด `32` datacenters                                                                                     | best effort ถ้า derive จาก hash                   | กรณีเฉพาะที่ worker มาจาก infra แต่ datacenter ไม่ได้ตั้ง                          |
| `AddSnowfake()` + ตั้งทั้งสองค่า                   | fixed         | fixed         | ขึ้นกับ `WorkerCapacity`; default `32`, expanded ได้สูงสุด `131072` workers ต่อ datacenter | สูงสุดเท่าที่ config discipline ทำได้ | production ที่ต้องการ predictable behavior                                                             |

คำว่า `best effort` ในที่นี้หมายถึง:

- ระบบจะ hash source ที่มีอยู่ให้กระจาย slot ได้ดีขึ้น
- แต่ยังมีโอกาส collision ได้ถ้าไม่มี allocator หรือ coordinator กลาง
- ดังนั้น topology ที่ต้องการ hard guarantee ควรแจกค่า explicit หรือใช้ lease allocator

### Scaling Rules

กฎจำง่ายเวลา estimate จำนวนโหนด:

- `DatacenterId fixed + WorkerId fixed` => ต้องไม่ซ้ำกันต่อคู่
- `DatacenterId fixed + WorkerId auto` => default ได้ `1024` live workers ใน datacenter นั้น และขยายได้ถึง `131072` ด้วย `WorkerCapacity`
- `DatacenterId auto + WorkerId auto` => ได้มากสุด `1024` live slots ใน ID space เดียว
- ถ้าคาดว่าจะเกิน `1024` ใน mode auto+auto หรือเกิน `WorkerCapacity` ใน mode fixed-datacenter => ต้องเปลี่ยน layout หรือแยกหลาย ID spaces
- ถ้า scale แบบ dynamic และต้องการ uniqueness แบบชัวร์ => hash-based auto ไม่พอ ควรมี allocator กลาง

ถ้าไม่ register `AddSnowfake()` และใช้ `Sfid.Generate()` ตรง ๆ:

- runtime จะ fallback ไปใช้ default `DatacenterId=0`
- runtime จะ fallback ไปใช้ default `WorkerId=0`
- ปลอดภัยเฉพาะ process เดี่ยว, local dev, และ test
- ไม่ควรใช้ใน cluster, multi-server, หรือ container auto scaling

แนวทางตอน deploy:

1. ให้ orchestrator หรือ infra กำหนด `DatacenterId` และ `WorkerId` ผ่าน config หรือ env vars
2. ห้ามมี 2 live instances ที่ใช้คู่ค่าเดียวกันพร้อมกัน
3. ควรมี NTP หรือ time sync ที่เสถียร
4. ถ้ากลัว clock drift เล็กน้อย ให้ตั้ง `ClockRegressionToleranceMilliseconds`
5. ถ้าใช้ standard layout หรือ mode auto+auto ให้กำหนดเพดาน replicas ให้สอดคล้องกับ capacity ของ mode นั้น
6. ถ้าใช้ expanded worker layout ให้กำหนด `WorkerCapacity` ให้ตรงกันทุก instance ที่แชร์ ID space เดียวกัน

ชื่อ config ที่ใช้ได้กับ registration path ปัจจุบัน:

- `Snowfake:DatacenterId`
- `Snowfake:WorkerId`
- `Snowfake:WorkerCapacity`
- `Snowfake:InstanceId`
- `Snowfake:CustomEpoch`
- `Snowfake:ClockRegressionToleranceMilliseconds`
- `ServiceRuntime:InstanceId`

หมายเหตุ:

- `Snowfake:InstanceId` เป็นชื่อที่แนะนำสำหรับ package `Snowfake.Ix`
- `ServiceRuntime:InstanceId` ยังรองรับเป็น compatibility fallback สำหรับ Cephalon

ตัวอย่าง `appsettings.json`:

```json
{
  "Snowfake": {
    "DatacenterId": 1,
    "WorkerId": 4,
    "WorkerCapacity": 1024,
    "InstanceId": "api-01",
    "CustomEpoch": "2010-11-04T01:42:54.657Z",
    "ClockRegressionToleranceMilliseconds": 2
  }
}
```

ตัวอย่าง environment variables:

```powershell
$env:Snowfake__DatacenterId = "1"
$env:Snowfake__WorkerId = "4"
$env:Snowfake__WorkerCapacity = "1024"
$env:Snowfake__InstanceId = "api-01"
$env:Snowfake__CustomEpoch = "2010-11-04T01:42:54.657Z"
$env:Snowfake__ClockRegressionToleranceMilliseconds = "2"
```

ถ้าไม่ตั้ง `Snowfake__InstanceId` และ `ServiceRuntime__InstanceId` ระบบจะพยายามหา instance identity จาก environment ตามลำดับนี้:

- `POD_NAME`
- `CONTAINER_APP_REPLICA_NAME`
- `WEBSITE_INSTANCE_ID`
- `HOSTNAME`
- `COMPUTERNAME`
- `Environment.MachineName`

แล้วนำค่าที่ได้ไปใช้เป็นส่วนหนึ่งของ auto node identity ถ้าไม่ได้ตั้ง `Snowfake:DatacenterId` และ `Snowfake:WorkerId` explicit

### Recommended Topologies

#### Single server หรือ local dev

- ใช้ default runtime ได้
- ถ้าจะให้ config ชัดขึ้นก็ตั้ง `Snowfake__DatacenterId=0` และ `Snowfake__WorkerId=0`
- ถ้าใช้แค่ `Sfid.Generate()` โดยไม่ register `AddSnowfake()` ก็ยังโอเคใน mode นี้

#### Fixed cluster เช่น VM หรือ app servers หลายเครื่อง

- ตั้ง `Snowfake__DatacenterId` คงที่ต่อ cluster หรือ region
- ตั้ง `Snowfake__WorkerId` ไม่ซ้ำกันต่อเครื่อง
- ตั้ง `ServiceRuntime__InstanceId` ให้สื่อความหมาย เช่น `api-01`, `api-02`, `api-03`

ตัวอย่าง:

- `api-01` => `DatacenterId=1`, `WorkerId=1`
- `api-02` => `DatacenterId=1`, `WorkerId=2`
- `api-03` => `DatacenterId=1`, `WorkerId=3`

ถ้าต้องการเกิน `32` replicas ใน datacenter เดียว:

- ตั้ง `Snowfake__DatacenterId` คงที่
- ไม่ตั้ง `Snowfake__WorkerId`
- ตั้ง `Snowfake__WorkerCapacity=1024` หรือมากกว่า
- ให้แต่ละ instance มี `ServiceRuntime__InstanceId` ที่ไม่ซ้ำกัน

#### Kubernetes StatefulSet

เหมาะที่สุดถ้าต้องการ strict uniqueness เพราะแต่ละ pod มี ordinal คงที่

- ใช้ `DatacenterId` คงที่ต่อ cluster หรือ region
- map ordinal ของ pod ไปเป็น `WorkerId`
- ถ้าใช้ standard layout ให้จำกัด replicas ไม่เกิน `32` ต่อ datacenter
- ถ้าต้องการมากกว่า `32` สามารถใช้ expanded worker layout โดยตั้ง `WorkerCapacity` ร่วมกันทั้ง StatefulSet

ตัวอย่างแนวคิด:

- `my-api-0` => `WorkerId=0`
- `my-api-1` => `WorkerId=1`
- `my-api-2` => `WorkerId=2`

#### Kubernetes Deployment + HPA หรือ container auto scaling ทั่วไป

กรณีนี้ต้องระวังที่สุด เพราะ replicas มาและไปได้ตลอด

- ถ้าต้องการความชัวร์ระดับ production ให้มี node-id allocator หรือ bootstrap script ที่แจก `WorkerId` ไม่ซ้ำกัน
- ถ้า infra แจก `WorkerId` แบบ explicit ไม่ได้ ให้ตั้งอย่างน้อย `ServiceRuntime__InstanceId` จากชื่อ pod หรือ container เพื่อให้ fallback hash แยก instances ได้ดีขึ้น
- auto mode ใหม่ใช้ได้เต็ม `1024` slots ของ `DatacenterId + WorkerId`
- ถ้าตรึง `DatacenterId` ไว้ สามารถใช้ `WorkerCapacity` เพื่อขยาย worker space ให้เกิน `32` ได้
- แต่ fallback hash ยังมีโอกาสชนได้ถ้าไม่มี coordinator กลาง
- ถ้าคาดว่าจะ scale เกิน `1024` replicas พร้อมกันในกลุ่มเดียว ต้องขยาย layout bits ของ library หรือทำ allocator หลายกลุ่ม

## Use Cases

ตัวอย่างด้านล่างช่วยเลือก mode ให้ตรงกับ topology มากขึ้น

### Use Case 1: Local Development หรือ Integration Test

ต้องการแค่ generate ID ได้ใน process เดียวโดยไม่สน cluster coordination

- ใช้ `Sfid.Generate()` ได้เลย
- ไม่จำเป็นต้อง register `AddSnowfake()`
- runtime จะ fallback เป็น `DatacenterId=0`, `WorkerId=0`

ตัวอย่าง:

```csharp
var id = Sfid.Generate();
```

เหมาะกับ:

- unit tests
- local CLI tools
- local dev ที่รัน instance เดียว

ไม่เหมาะกับ:

- multi-server production
- container auto scaling

### Use Case 2: VM หรือ Fixed Cluster หลายเครื่อง

ต้องการ behavior ที่ predictable และ deploy topology ค่อนข้างนิ่ง

- กำหนด `DatacenterId` คงที่ต่อ cluster หรือ region
- กำหนด `WorkerId` ไม่ซ้ำกันต่อเครื่อง
- เรียก `AddSnowfake()` ตอน startup

ตัวอย่าง:

- `api-01` => `DatacenterId=1`, `WorkerId=1`
- `api-02` => `DatacenterId=1`, `WorkerId=2`
- `api-03` => `DatacenterId=1`, `WorkerId=3`

เหมาะกับ:

- VM farms
- app servers
- fixed replicas ที่ infra คุมหมายเลขได้

### Use Case 3: Fixed Datacenter แต่ปล่อย Worker เป็น Auto

ต้องการตรึง cluster หรือ region ไว้ด้วย `DatacenterId` แต่ยังไม่อยาก assign `WorkerId` ทีละเครื่อง

- ตั้ง `Snowfake:DatacenterId`
- ไม่ตั้ง `Snowfake:WorkerId`
- ระบบจะ derive `WorkerId` จาก `InstanceId`
- ถ้าไม่ตั้ง `Snowfake:WorkerCapacity` เพิ่ม ระบบจะ default เป็น `1024`

ตัวอย่าง:

```json
{
  "Snowfake": {
    "DatacenterId": 2,
    "WorkerCapacity": 1024
  },
  "ServiceRuntime": {
    "InstanceId": "api-07"
  }
}
```

ผลลัพธ์:

- capacity สูงสุด default คือ `1024` live workers ใน datacenter `2`
- ถ้าต้องการมากกว่านี้สามารถเพิ่ม `WorkerCapacity` ได้สูงสุด `131072`
- ใช้ง่ายกว่าการ assign worker เองทุกเครื่อง
- แต่ยังเป็น best effort ถ้า derive จาก hash
- throughput ต่อ worker จะลดลงเมื่อ `WorkerCapacity` สูงขึ้น

เหมาะกับ:

- cluster ที่ต้องการ group ตาม region/tenant/zone
- ระบบที่อยากล็อก datacenter semantics ไว้ก่อน

ไม่เหมาะกับ:

- workload ที่ต้องการ hard guarantee โดยไม่มี allocator กลาง
- autoscaling ที่ต้องการ uniqueness แบบชัวร์ 100% แต่ไม่มี allocator กลาง

### Use Case 4: Kubernetes StatefulSet

ต้องการ uniqueness ที่คาดเดาได้จาก pod ordinal

- ใช้ `DatacenterId` คงที่ต่อ cluster
- map pod ordinal ไปเป็น `WorkerId`
- ถ้าใช้ standard layout ให้จำกัด replicas ต่อ datacenterไม่เกิน `32`
- ถ้าต้องการมากกว่า `32` ให้ตั้ง `WorkerCapacity` ให้เท่ากันทั้ง StatefulSet

ตัวอย่าง mapping:

- `orders-api-0` => `WorkerId=0`
- `orders-api-1` => `WorkerId=1`
- `orders-api-2` => `WorkerId=2`

เหมาะกับ:

- workload ที่ต้องการ stable identity
- stateful services
- cluster ที่ infra ส่ง ordinal ให้ได้

### Use Case 5: Deployment + HPA ที่ยังไม่มี Allocator กลาง

ต้องการใช้ config ชุดเดียวกันทุก instance และให้ระบบช่วยหา slot เอง

- เรียก `AddSnowfake()`
- ไม่ตั้งทั้ง `DatacenterId` และ `WorkerId`
- ตั้ง `ServiceRuntime:InstanceId` ให้ชัดที่สุดเท่าที่ทำได้

ตัวอย่าง:

```powershell
$env:ServiceRuntime__InstanceId = "orders-api-6f98d4d57c-jg5nt"
```

ผลลัพธ์:

- ระบบจะ hash `(ApplicationName, InstanceId)` ไปเป็น `1024` node slots
- ใช้ capacity ของ `DatacenterId + WorkerId` ได้เต็ม layout
- เหมาะเป็น fallback ระหว่างยังไม่มี allocator กลาง

ข้อควรระวัง:

- ยังไม่ใช่ hard guarantee
- ถ้า scale ใหญ่มากหรือมี SLA เข้ม ควรเปลี่ยนไปใช้ explicit allocation หรือ lease allocator

### Use Case 6: EF Core Generate-on-Save

ต้องการไม่ต้อง set key ตอน `new` entity และไม่อยากกิน ID ทิ้งก่อน persist

- mark key ด้วย `HasSnowfakeKey()`
- ปล่อยให้ `AssignSnowfakeKeys()` เติมค่าใน `SaveChanges`

ตัวอย่าง:

```csharp
public sealed class UserEntity
{
    public Sfid id { get; set; }
    public string email { get; set; } = default!;
}

modelBuilder.Entity<UserEntity>(entity =>
{
    entity.HasKey(user => user.id);
    entity.Property(user => user.id).HasSnowfakeKey();
});
```

เหมาะกับ:

- entity ที่ไม่ต้องใช้ ID ก่อน persist
- ลด boilerplate ตอน create object

ไม่เหมาะกับ:

- flow ที่ต้องเอา ID ไปใช้ใน domain event, outbox, หรือ URL ก่อน `SaveChanges`

### Use Case 7: Generate ID ก่อน Persist

ต้องการใช้ ID ทันทีตั้งแต่ก่อน insert database

- inject `ISfidGenerator` หรือใช้ `Sfid.Generate()`
- สร้าง ID ก่อน `Add(...)`

ตัวอย่าง:

```csharp
var order = new OrderEntity
{
    Id = generator.Next<OrderId>(),
};
```

เหมาะกับ:

- outbox/event sourcing
- correlation ids
- APIs ที่ต้องคืน ID กลับตั้งแต่ก่อน transaction จบ

## EF Core Integration

`Snowfake.Ef` เป็น project สำหรับ EF Core integration ของ `Snowfake.Ix` และตัวอย่างปัจจุบันใช้ namespace `Snowfake.ef`

ตัวอย่าง `using` ชุดมาตรฐาน:

```csharp
using Snowfake.Ix;
using Snowfake.Ix.Abstractions;
using Snowfake.ef;
```

### Store As Int64

เหมาะกับ relational database ที่รองรับ `bigint` ดีอยู่แล้ว:

ถ้าใช้ `Sfid` ตรง ๆ:

```csharp
public sealed class UserEntity
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
}

modelBuilder.Entity<UserEntity>(entity =>
{
    entity.HasKey(user => user.id);
    entity.Property(user => user.id).HasSnowfakeKey();
    entity.Property(user => user.tenant_id).HasSnowfakeConversion();
});
```

ถ้าใช้ typed ID:

```csharp
using Microsoft.EntityFrameworkCore;
using Snowfake.Ix;
using Snowfake.Ix.Abstractions;
using Snowfake.ef;

public readonly record struct OrderId(long Value) : ISfid<OrderId>
{
    public static OrderId FromInt64(long value)
        => new(value);
}

public sealed class OrderEntity
{
    public OrderId Id { get; set; }
}

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<OrderEntity> Orders => Set<OrderEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OrderEntity>(entity =>
        {
            entity.HasKey(order => order.Id);
            entity.Property(order => order.Id).HasSnowfakeKey();
        });
    }
}
```

### Store As String

เหมาะกับ provider ที่ไม่สะดวกกับ `long`, integration ที่ต้องการเก็บเป็น string, หรือกรณี frontend/JSON ecosystem ที่ต้องการหลีกเลี่ยง precision issues:

```csharp
modelBuilder.Entity<OrderEntity>(entity =>
{
    entity.HasKey(order => order.Id);
    entity.Property(order => order.Id).HasSnowfakeKey(SfidStorageKind.String);
});
```

เมื่อใช้ `String`:

- library จะใช้ `SfidToStringConverter<TId>`
- ตั้ง `ValueComparer` ให้ด้วย
- กำหนด `MaxLength(32)` อัตโนมัติ

ดู helper ที่ [SfidPropertyBuilderExtensions.cs](/d:/SaaS/Cephalon/Snowfake.Ef/SfidPropertyBuilderExtensions.cs) และ enum ที่ [SfidStorageKind.cs](/d:/SaaS/Cephalon/Snowfake.Ef/SfidStorageKind.cs)

### Value Generator

ถ้าต้องการ generate key ผ่าน EF Core เอง สามารถใช้ `SfidValueGenerator<TId>` ได้:

```csharp
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Snowfake.Ix;
using Snowfake.Ix.Abstractions;
using Snowfake.ef;

public readonly record struct OrderId(long Value) : ISfid<OrderId>
{
    public static OrderId FromInt64(long value)
        => new(value);
}

var generator = new SfidGenerator(
    new SfidOptions
    {
        DatacenterId = 1,
        WorkerId = 2,
    });

var valueGenerator = new SfidValueGenerator<OrderId>(generator);
```

หมายเหตุ:

- helper `HasSnowfakeKey(...)` ยังตั้ง `ValueGeneratedNever()`
- แต่ตอนนี้ `HasSnowfakeKey(...)` จะ mark property ไว้สำหรับ generate-on-save
- ถ้าเรียก `dbContext.AssignSnowfakeKeys()` ก่อน `base.SaveChanges(...)` ระบบจะเติมค่าเฉพาะ key ที่ยังเป็นค่า default
- ใน `Cephalon.Core` flow นี้ถูก wire ไว้แล้วใน `AuditableDbContextBase`

ดู implementation ที่ [SfidValueGenerator.cs](/d:/SaaS/Cephalon/Snowfake.Ef/SfidValueGenerator.cs) และ [SnowfakeDbContextExtensions.cs](/d:/SaaS/Cephalon/Snowfake.Ef/SnowfakeDbContextExtensions.cs)

## Recommended Application Pattern

ตอนนี้มี 3 pattern หลัก:

1. generate เองผ่าน `ISfidGenerator`
2. generate แบบ static ผ่าน `Sfid.Generate()`
3. ปล่อยให้ EF เติมให้ตอน `SaveChanges`

pattern ที่ปลอดภัยและชัดที่สุดในหลายระบบยังคงเป็น generate ID ก่อน `Add(...)` entity:

```csharp
var order = new OrderEntity
{
    Id = generator.Next<OrderId>(),
};

dbContext.Orders.Add(order);
await dbContext.SaveChangesAsync(ct);
```

ข้อดี:

- ID พร้อมใช้ตั้งแต่ก่อน persist
- เอาไปใช้ใน domain event, outbox message, correlation id หรือ URL ได้ทันที
- ลด coupling กับ EF Core internals

แต่ถ้าต้องการลด boilerplate ตอนสร้าง entity:

- ใช้ `HasSnowfakeKey()` กับ property key
- แล้วเรียก `AssignSnowfakeKeys()` ใน `SaveChanges`
- วิธีนี้จะไม่กิน ID ทิ้งตอนแค่ `new` object แต่ ID จะยังไม่มีค่าจนกว่าจะ save

## Integration Checklist

ก่อนเอา Snowfake ไปใช้กับ project ใหม่:

1. ตัดสินใจก่อนว่าจะใช้ `Sfid` ตรง ๆ หรือ typed IDs
2. ถ้าใช้ cluster หรือ auto scaling ให้แจก `DatacenterId` และ `WorkerId` ให้แต่ละ instance ไม่ซ้ำกัน
3. ถ้าใช้ EF Core ให้เลือกว่าจะเก็บเป็น `bigint` หรือ `string`
4. ถ้า response ไป frontend JavaScript หนักมาก ให้พิจารณา serialize เป็น string
5. ถ้ามี migration จาก `Guid` ให้เตรียม data migration plan ก่อน

## Performance Notes

`SfidGenerator` ใช้ in-process lock หนึ่งตัวต่อ generator instance เพื่อให้:

- sequence ใน millisecond เดียวกันถูกต้อง
- ไม่เกิด ID ซ้ำจาก concurrent calls ภายใน process
- พฤติกรรม deterministic เวลาถูก clock regression

แนวทางใช้งาน:

- ใช้ generator แบบ singleton ต่อหนึ่ง process
- ไม่ควรสร้าง generator ใหม่ทุก request
- สำหรับ throughput สูงมาก ให้ให้แต่ละ process มี `(DatacenterId, WorkerId)` ของตัวเองแทนการแชร์ generator ข้าม process
- ถ้าเพิ่ม `WorkerCapacity` เพื่อขยาย worker space ให้คำนวณ throughput ต่อ process ใหม่ด้วย เพราะ sequence bits จะลดลง
- ถ้าใช้ `Sfid.Generate()` และ `AddSnowfake()` ใน process เดียวกัน ตอนนี้ทั้ง static runtime และ DI จะใช้ generator instance เดียวกัน

## Testing

รัน tests ของ `Snowfake` ได้ด้วย:

```powershell
dotnet test Snowfake.Test\Snowfake.Test.csproj -m:1 /p:UseSharedCompilation=false
```

test coverage ปัจจุบันครอบคลุม:

- uniqueness และ ascending order
- concurrent generation
- cluster node uniqueness
- `Sfid` round-trip
- typed ID round-trip
- EF Core string/int64 conversion

ดูตัวอย่างจริงที่ [SnowfakeGeneratorTests.cs](/d:/SaaS/Cephalon/Snowfake.Test/SnowfakeGeneratorTests.cs)

## Benchmark

รัน benchmark ได้ด้วย:

```powershell
dotnet run --project Snowfake.Benchmark\Snowfake.Benchmark.csproj -c Release
```

benchmark ปัจจุบันวัด:

- `NextId()`
- `Next<Sfid>()`
- `Next<OrderId>()`

ดู runner ที่ [Program.cs](/d:/SaaS/Cephalon/Snowfake.Benchmark/Program.cs) และ benchmark class ที่ [SnowfakeGeneratorBenchmarks.cs](/d:/SaaS/Cephalon/Snowfake.Benchmark/SnowfakeGeneratorBenchmarks.cs)

## Operational Checklist

ก่อนใช้งานจริงใน production:

1. กำหนดวิธีแจก `DatacenterId` และ `WorkerId` ให้ชัด
2. บังคับไม่ให้ node สองตัวใช้คู่ค่าเดียวกันพร้อมกัน
3. มี time synchronization ที่เชื่อถือได้
4. ถ้าใช้ expanded worker layout ให้กำหนด `WorkerCapacity` ให้ตรงกันทั้ง cluster
5. ตัดสินใจว่าจะเก็บใน DB เป็น `bigint` หรือ `string`
6. ถ้า frontend ใช้ JavaScript หนักมาก ให้ระวัง precision ของเลข 64-bit และพิจารณา serialize เป็น string

## Troubleshooting

### ถ้า application ไม่ได้ใช้ EF Core เลย

- อย่า reference `Snowfake.Ef`
- ใช้ `Snowfake.Ix` อย่างเดียวจะเบากว่าและไม่มี EF dependency ติดมาด้วย

### ถ้า provider ไม่เหมาะกับ `bigint`

- ใช้ `HasSnowfakeKey(SfidStorageKind.String)`
- หรือใช้ `HasSnowfakeConversion(SfidStorageKind.String)` กับ foreign keys

### ถ้า cluster ใหญ่ขึ้นแล้วกลัว ID ชนกัน

- อย่าให้ `(DatacenterId, WorkerId)` ซ้ำกันข้าม nodes
- อย่า clone config ของหลาย replicas แล้วลืม override ค่า worker
- ให้ infra/orchestrator เป็นคนแจกค่าแทน hard-code
- ถ้าใช้ `Deployment` หรือ `HPA` อย่าพึ่ง fallback hash อย่างเดียวถ้าต้องการ hard guarantee
- ถ้า fix `DatacenterId` ไว้แล้ว ตอนนี้ default auto worker จะได้ `1024` workers ใน datacenter นั้น
- ถ้าจะเกิน `1024` replicas ต่อ datacenter ให้เพิ่ม `WorkerCapacity` หรือขยาย layout เพิ่มอีกชั้น
- ถ้าปล่อย auto ทั้ง `DatacenterId` และ `WorkerId` จะใช้ได้สูงสุด `1024` slots แต่ยังเป็น best effort

## Related Files

- [Snowfake.ix.csproj](/d:/SaaS/Cephalon/Snowfake.Ix/Snowfake.ix.csproj)
- [Snowfake.Ef.csproj](/d:/SaaS/Cephalon/Snowfake.Ef/Snowfake.Ef.csproj)
- [SfidGenerator.cs](/d:/SaaS/Cephalon/Snowfake.Ix/SfidGenerator.cs)
- [SfidOptions.cs](/d:/SaaS/Cephalon/Snowfake.Ix/SfidOptions.cs)
- [SfidRuntime.cs](/d:/SaaS/Cephalon/Snowfake.Ix/SfidRuntime.cs)
- [SfidPropertyBuilderExtensions.cs](/d:/SaaS/Cephalon/Snowfake.Ef/SfidPropertyBuilderExtensions.cs)
- [SnowfakeDbContextExtensions.cs](/d:/SaaS/Cephalon/Snowfake.Ef/SnowfakeDbContextExtensions.cs)
- [SnowfakeGeneratorTests.cs](/d:/SaaS/Cephalon/Snowfake.Test/SnowfakeGeneratorTests.cs)
- [SnowfakeGeneratorBenchmarks.cs](/d:/SaaS/Cephalon/Snowfake.Benchmark/SnowfakeGeneratorBenchmarks.cs)
