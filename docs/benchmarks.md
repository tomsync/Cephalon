# Benchmarks

เอกสารนี้มีไว้ให้ developer เข้าใจว่า benchmark ใน solution นี้มีไว้ทำอะไร, รันยังไง, และควรใช้ผลลัพธ์อย่างไรตอน refactor หรือเพิ่ม feature

## 1. Benchmark projects

benchmark projects ใน solution นี้แยกขอบเขตชัดเจนระหว่าง shared foundation, sample app และ distributed ID library:

- `Cephalon.Benchmark`
- `Neza.Benchmark`
- `Snowfake.Benchmark`

## 2. สิ่งที่ benchmark อยู่ตอนนี้

### `Cephalon.Benchmark`

เน้น shared foundation และ hot paths ใน core เช่น:

- outbox persistence
- batch update behavior
- infrastructure-level performance ที่ project อื่นใช้ Cephalon ก็จะได้ประโยชน์ด้วย

### `Neza.Benchmark`

เน้น sample app query paths เช่น:

- user read repository
- read model path
- business-facing paths ของ `Neza` ที่ไม่ควรถูกรวมเข้า benchmark ของ shared foundation

### `Snowfake.Benchmark`

เน้น benchmark ของ distributed ID generator เอง เช่น:

- `NextId()`
- `Next<Sfid>()`
- typed ID generation
- parsing/decomposition hot paths ในอนาคต

## 3. วิธีรัน

```powershell
dotnet run --project Cephalon.Benchmark\Cephalon.Benchmark.csproj -c Release
dotnet run --project Neza.Benchmark\Neza.Benchmark.csproj -c Release
dotnet run --project Snowfake.Benchmark\Snowfake.Benchmark.csproj -c Release
```

รายงานถูกเขียนลง:

```text
BenchmarkDotNet.Artifacts/results
```

## 4. ตัวอย่างผลที่เคยวัดได้

- outbox `MarkProcessedAsync`
  - before: `48.37 ms`
  - after: `16.55 ms`
  - improvement: ประมาณ `65%`

- user read `FindAsync`
  - before: `33.419 us`
  - after: `8.901 us`
  - improvement: ประมาณ `73%`

## 5. ทำไม benchmark สำคัญ

เพราะช่วยให้:

- ไม่ optimize แบบเดา
- ตัดสินใจจากตัวเลขจริง
- ป้องกัน regression บน hot paths
- เปรียบเทียบ query shapes หรือ batching strategies ได้ตรงขึ้น

## 6. แนวทางเวลาจะเพิ่ม benchmark ใหม่

เหมาะกับ path ที่:

- มีโอกาสเป็น hot path
- ถูกเรียกบ่อยมาก
- กิน I/O หรือ allocations สูง
- เป็น critical infrastructure path

ตัวอย่าง candidate รอบถัดไป:

- list/search queries
- tenant-aware routing overhead
- outbox publish under multi-tenant load
- identity login/token issuance paths

## 7. วิธีตัดสินใจว่า benchmark ควรอยู่ project ไหน

ใช้หลักเดียวกับ tests:

- ถ้าเป็น benchmark ของ reusable foundation ให้ใส่ `Cephalon.Benchmark`
- ถ้าเป็น benchmark ของ sample app หรือ business path ให้ใส่ `Neza.Benchmark`
- ถ้าเป็น benchmark ของ `Snowfake.Ix` หรือ `Snowfake.Ef` integration ให้ใส่ `Snowfake.Benchmark`
