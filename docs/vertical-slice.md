# Vertical Slice

เอกสารนี้อธิบายแนวคิด `Vertical Slice Architecture` ที่ใช้ใน solution นี้ และวิธีนำไปใช้ต่อเวลาพัฒนา feature ใหม่

## 1. Vertical Slice คืออะไร

Vertical Slice คือการจัดโค้ดตาม “feature” หรือ “use case” แทนที่จะจัดตาม technical layer แบบแยก `Controllers`, `Services`, `Repositories`, `Dtos` ไว้คนละโฟลเดอร์ทั้งหมด

ในแนวคิดนี้ feature หนึ่งชุดจะรวมสิ่งที่เกี่ยวข้องกับ use case นั้นไว้ใกล้กัน เช่น:

- request
- response
- command / query
- handler
- validator
- endpoint

## 2. ทำไม solution นี้เลือกใช้ Vertical Slice

เพราะ solution นี้ต้องการ:

- ให้ feature ใหม่เพิ่มได้ง่าย
- ให้ developer หาโค้ดของ use case เดียวกันเจอเร็ว
- ให้การเปลี่ยนแปลงกระทบเป็นบริเวณเล็ก ๆ
- ให้ codebase โตโดยไม่ทำให้ `Program.cs` หรือ service layer กลางบวม

Vertical Slice เข้ากันได้ดีกับ:

- `Minimal API`
- `Wolverine`
- `CQRS`

## 3. Vertical Slice ใน solution นี้อยู่ตรงไหน

ตัวอย่างชัดที่สุดอยู่ใน `Neza.Features`

ตัวอย่าง slices:

- `Neza.Features/Users`
- `Neza.Features/Identity`
- `Neza.Features/Tenants`

แต่ละ folder มักเก็บของที่เกี่ยวกับ feature นั้นโดยตรง

## 4. โครงของ slice โดยทั่วไป

ตัวอย่างเชิงแนวคิด:

```text
Neza.Features/
  Users/
    UsersEndpoints.cs
    UserQueryHandler.cs
    CreateUserHandler.cs
    CreateUserRequest.cs
    UserResponse.cs
    CreateUserCommand.cs
    ListUsersQuery.cs
```

นี่ทำให้เวลา developer จะตาม flow `GET /api/v1/users` หรือ `POST /api/v1/users` สามารถเริ่มจาก folder เดียวได้เลย

## 5. Vertical Slice ทำงานร่วมกับ CQRS อย่างไร

ใน solution นี้ Vertical Slice ไม่ได้มาแทน CQRS แต่ใช้คู่กัน

### CQRS บอกว่า

- query เอาไว้อ่าน
- command เอาไว้เขียน

### Vertical Slice บอกว่า

- use case ที่เกี่ยวข้องควรอยู่ใกล้กัน

ตัวอย่าง:

- `ListUsersQuery`
- `UserQueryHandler`
- `UsersEndpoints`

ทั้งหมดเป็นส่วนของ `Users` slice เดียวกัน

## 6. ตัวอย่าง flow ของ slice จริง

### `GET /api/v1/users`

developer ใหม่ควรไล่ดูแบบนี้:

1. `UsersEndpoints.cs`
2. `ListUsersQuery`
3. `UserQueryHandler`
4. `IUserReadRepository`
5. `UserReadRepository`

ข้อดีคือ flow ของ feature ถูกวางเป็นเส้นตั้งแต่ transport ไปถึง persistence

## 7. ข้อดีของ Vertical Slice

- หาโค้ดตาม use case ได้ง่าย
- ลดการกระโดดข้ามโฟลเดอร์ไปมา
- ลด “God service” หรือ service กลางที่โตเกินไป
- เหมาะกับทีมที่พัฒนา feature เป็นเรื่อง ๆ
- แก้ไข feature หนึ่งมักกระทบพื้นที่จำกัด

## 8. สิ่งที่ไม่ควรทำ

แม้จะใช้ Vertical Slice แต่ยังต้องระวัง:

- อย่าเอา reusable infrastructure ไว้ใน slice ถ้ามัน generic พอจะอยู่ `Cephalon.Core`
- อย่าเอา helper/converter/localization ที่ reusable ได้ไปกองใน feature ถ้ามันควรอยู่ `Cephalon.Extensions`
- อย่าให้ slice หนึ่งกลายเป็น dumping ground ของหลาย use cases ที่ไม่เกี่ยวกัน

## 9. เมื่อไหร่ควรย้าย code ออกจาก slice

ย้ายขึ้น `Cephalon.Core` เมื่อ:

- เป็น runtime infrastructure
- เป็น middleware / startup / persistence abstraction
- เป็น multi-tenancy / outbox / health / migration concern

ย้ายขึ้น `Cephalon.Extensions` เมื่อ:

- เป็น helper
- เป็น common model
- เป็น converter
- เป็น localization/resource logic
- frontend ก็อาจ reuse ได้

## 10. Checklist เวลาเพิ่ม slice ใหม่

1. สร้าง folder ใหม่ใน `Neza.Features`
2. วาง requests/responses ของ feature ไว้ใน slice เดียวกัน
3. วาง command/query และ handlers ใน slice เดียวกัน
4. สร้าง endpoint ที่ implement ผ่าน `IVersionedEndpoint`
5. ถ้ามี persistence implementation ให้เพิ่มใน `Neza.Infrastructure`
6. ถ้าของบางอย่าง generic พอ ให้ย้ายไป `Cephalon.*`

## 11. สรุปสั้น ๆ

ถ้าจะจำแค่ประโยคเดียว:

> ใน solution นี้ เราจัดโค้ดตาม feature/use case เป็นหลัก และใช้ `Cephalon.*` สำหรับ reusable foundation ที่ไม่ควรติดอยู่กับ feature ใด feature หนึ่ง
