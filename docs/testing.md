# Testing

เอกสารนี้อธิบายขอบเขตของ test projects ใน solution และกติกาสำคัญที่ต้องจำคือ `Cephalon.*`, `Neza.*` และ `Snowfake.*` แยก test responsibility กัน

## 1. หลักการสำคัญ

test projects ใน solution นี้แยกเป็น 3 กลุ่ม:

- `Cephalon.Tests`
- `Neza.Tests`
- `Snowfake.Test`

แนวคิดคือ:

- `Cephalon.Tests` ทดสอบ shared foundation
- `Neza.Tests` ทดสอบ sample application
- `Snowfake.Test` ทดสอบ distributed ID library และ EF integration ของมันเอง

อย่าปนความรับผิดชอบของสองกลุ่มนี้เข้าด้วยกัน

## 2. `Cephalon.Tests` ใช้ทดสอบอะไร

`Cephalon.Tests` มีไว้สำหรับทดสอบ code ที่ reusable และควรใช้กับหลาย project ได้ เช่น:

- `Cephalon.Core`
- `Cephalon.Extensions`
- shared runtime behavior
- common abstractions
- shared utilities
- shared infrastructure contracts

ตัวอย่างสิ่งที่ควรอยู่ใน `Cephalon.Tests`:

- `ResultModel` behavior
- config loader behavior
- database provider resolution
- audit base behavior
- migration orchestration behavior
- shared multi-tenancy infrastructure behavior

## 3. `Neza.Tests` ใช้ทดสอบอะไร

`Neza.Tests` มีไว้สำหรับ sample app หรือ domain-specific behavior ของ `Neza` เช่น:

- feature-level behavior
- application-specific integration points
- sample app composition
- domain-specific policies

ตัวอย่างสิ่งที่ควรอยู่ใน `Neza.Tests`:

- tenant endpoint behavior ของ `Neza`
- feature-specific scenarios
- app-specific integration tests

## 4. วิธีตัดสินใจว่า test ควรอยู่ project ไหน

ถามคำถามนี้:

> ถ้าพรุ่งนี้ลบ `Neza` ออกแล้วสร้าง app ใหม่บน `Cephalon` test นี้ยังมีค่าอยู่ไหม

ถ้าคำตอบคือ “ยังมี” ให้ใส่ `Cephalon.Tests`  
ถ้าคำตอบคือ “ไม่แล้ว เพราะผูกกับ sample app นี้” ให้ใส่ `Neza.Tests`

สำหรับ `Snowfake` ใช้คำถามเพิ่มอีกข้อ:

> test นี้กำลังทดสอบ generator/parser/converter/value generator ของ `Snowfake` เองหรือไม่

ถ้าคำตอบคือ “ใช่” ให้ใส่ `Snowfake.Test`

## 5. วิธีรัน

### รัน shared foundation tests

```powershell
dotnet test Cephalon.Tests\Cephalon.Tests.csproj -m:1 /p:UseSharedCompilation=false
```

### รัน sample application tests

```powershell
dotnet test Neza.Tests\Neza.Tests.csproj -m:1 /p:UseSharedCompilation=false
```

### รัน Snowfake tests

```powershell
dotnet test Snowfake.Test\Snowfake.Test.csproj -m:1 /p:UseSharedCompilation=false
```

### รันทั้ง solution

```powershell
dotnet test Cephalon.slnx -m:1 /p:UseSharedCompilation=false
```

## 6. Checklist เวลาเพิ่ม test ใหม่

1. ถามก่อนว่า test นี้ reusable หรือ app-specific
2. ถ้าเกี่ยวกับ `Cephalon.Core` หรือ `Cephalon.Extensions` ให้เริ่มคิดที่ `Cephalon.Tests`
3. ถ้าเกี่ยวกับ `Neza.Features` หรือ behavior เฉพาะ app ให้เริ่มคิดที่ `Neza.Tests`
4. ถ้าเกี่ยวกับ `Snowfake.Ix` หรือ `Snowfake.Ef` ให้เริ่มคิดที่ `Snowfake.Test`
5. อย่าใส่ test ของ sample app ลง `Cephalon.Tests` เพียงเพราะเรียก shared code ผ่านทาง app
