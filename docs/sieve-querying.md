# Sieve Querying

เอกสารนี้สรุป syntax ของ `SieveModel` และ behavior ของ `Cephalon.Core/Extensions/SieveDynamicLinqHelper.cs` สำหรับ endpoint ที่รองรับ `filters`, `sorts`, `search`, `page`, และ `page_size`

ตัวอย่างในหน้านี้เขียนเป็นรูปแบบ query string ที่อ่านง่ายก่อนส่งจริง
เวลายิง HTTP จริง browser หรือ frontend ควร URL encode ค่าเสมอ
ฝั่ง Blazor มีตัวช่วยใน `Frontend/Nezaapp.Shared/Utilities/SieveQueryStringBuilder.cs`

## Query Parameters

- `page`
  - เลขหน้าปัจจุบัน เริ่มที่ `1`
- `page_size`
  - จำนวนรายการต่อหน้า
- `filters`
  - filter expression หลัก
- `sorts`
  - sort expression
- `search`
  - full-text search แบบรวมหลาย field

## Property Path

ตัว helper รองรับ path หลัก 4 แบบ

- scalar property
  - `id`
  - `email`
- nested object
  - `profile.city`
  - `profile.rank`
- scalar collection / array
  - `tags[]`
- nested collection / nested array
  - `orders[].status`
  - `orders[].items[].sku`
  - `orders[].items[].amount`

หลักการสำคัญ:

- leaf property ที่จะ filter หรือ sort ต้องมี `[Sieve]`
- parent object หรือ parent collection ไม่จำเป็นต้องมี `[Sieve]` ถ้าไม่ได้ filter ตัวมันเองโดยตรง
- ถ้า collection เป็น scalar collection เช่น `string[] tags` แล้วต้องการ filter แบบ `tags[]==vip` ให้ใส่ `[Sieve]` ที่ property `tags`

## Supported Operators

| Operator | Meaning | Example |
| --- | --- | --- |
| `==` | equals | `id==10` |
| `!=` | not equals | `status!=deleted` |
| `>` | greater than | `created_at>2026-03-01T00:00:00Z` |
| `<` | less than | `amount<100` |
| `>=` | greater than or equal | `amount>=100` |
| `<=` | less than or equal | `amount<=100` |
| `@=` | contains | `email@=example.com` |
| `!@=` | not contains | `email!@=spam` |
| `_=` | starts with | `display_name_=Ali` |
| `!_=` | not starts with | `display_name!_=Test` |
| `_-=` | ends with | `email_-=example.com` |
| `!_-=` | not ends with | `email!_-=example.com` |
| `@=*` | contains ignore case | `email@=*EXAMPLE.COM` |
| `!@=*` | not contains ignore case | `email!@=*spam` |
| `_=*` | starts with ignore case | `display_name_=*ali` |
| `!_=*` | not starts with ignore case | `display_name!_=*test` |
| `_-=*` | ends with ignore case | `email_-=*EXAMPLE.COM` |
| `!_-=*` | not ends with ignore case | `email!_-=*example.com` |
| `==*` | equals ignore case | `profile.city==*bangkok` |
| `!=*` | not equals ignore case | `profile.city!=*bangkok` |

## Logical Operators

- top-level `,`
  - หมายถึง `AND`
- top-level `||`
  - หมายถึง `OR`
- `(...)`
  - ใช้ group expression
- `[a|b|c]`
  - value list แบบ `OR`
- `[a,b,c]`
  - value list แบบ `AND`

ตัวอย่าง:

```text
email@=*example.com,profile.city==Bangkok
```

ความหมาย:

```text
email contains "example.com" AND profile.city equals "Bangkok"
```

```text
profile.city==Bangkok||profile.city==Chiang Mai
```

ความหมาย:

```text
profile.city equals "Bangkok" OR profile.city equals "Chiang Mai"
```

```text
(profile.city==Bangkok,tags[]==vip)||orders[].items[].sku==SKU-002
```

ความหมาย:

```text
(profile.city == Bangkok AND tags contains vip)
OR
(any order item sku == SKU-002)
```

## Filter Examples

### Scalar

```text
filters=id==10
filters=email@=*example.com
filters=display_name==Alice\, Prime
filters=created_at>=2026-03-01T00:00:00Z
filters=id==[1|2|3]
filters=id==[1,2]
```

### Nested Object

```text
filters=profile.city==Bangkok
filters=profile.rank>=2
filters=profile.city==*bangkok
filters=(profile.city==Bangkok,profile.rank>=2)
```

### Scalar Collection / Array

```text
filters=tags[]==vip
filters=tags[]@=*partner
filters=tags[]==[vip|staff]
filters=tags[]!=guest
```

หมายเหตุ:

- collection filter จะตีความเป็น `Any(...)`
- `tags[]==vip` หมายถึงมีอย่างน้อย 1 item ใน `tags` ที่เท่ากับ `vip`

### Nested Collection / Nested Array

```text
filters=orders[].status==paid
filters=orders[].items[].sku==SKU-001
filters=orders[].items[].amount>=100
filters=(orders[].status==paid,orders[].items[].amount>=100)
filters=orders[].items[].sku==[SKU-001|SKU-002|SKU-003]
```

### Mixed Filters

```text
filters=(profile.city==Bangkok,tags[]==vip)||orders[].items[].sku==SKU-002
filters=orders[].items[].amount>=100,email!@=delta
filters=(profile.city==Bangkok||profile.city==Chiang Mai),created_at>=2026-03-01T00:00:00Z
filters=(tags[]==vip||tags[]==staff),(orders[].status==paid||orders[].status==draft)
```

## Search Examples

`search` ใช้กับทุก field ที่ประกาศ `[Sieve(CanSearch = true)]`

- string field จะใช้ contains-like (`%term%`) แบบไม่สนตัวพิมพ์เล็กใหญ่
- numeric และ searchable scalar field อื่นจะพยายามใช้ contains-like จาก string representation เป็นหลัก
- ถ้า term แปลงเป็นชนิดข้อมูลปลายทางได้ ระบบจะพยายาม match แบบ exact ให้ด้วย

ตัวอย่าง:

```text
search=bravo
search=bangkok
search=bangkok sku-003
search=2026-03-01T08:00:00Z
search=1
```

ความหมายของ `search=bangkok sku-003`:

- แต่ละ term ใช้ `AND`
- ในแต่ละ term จะไล่หาแบบ `OR` ข้าม field ที่รองรับ
- ดังนั้น item ต้อง match ทั้ง `bangkok` และ `sku-003`

## Sort Examples

รองรับ sort สำหรับ scalar property และ nested object property

```text
sorts=id
sorts=-created_at
sorts=profile.rank,-created_at
sorts=profile.city
```

หลักการ:

- ไม่ใส่ `-` = ascending
- ใส่ `-` นำหน้า = descending
- sort หลาย field คั่นด้วย `,`
- nested object sort เป็น null-safe

## Sort Limitations

ตอนนี้ยังไม่รองรับ sort ผ่าน collection path โดยตรง เพราะความหมายเชิงธุรกิจยังคลุมเครือและ translation ของ provider อาจไม่สม่ำเสมอ

ตัวอย่างที่ยังไม่รองรับ:

```text
sorts=tags[]
sorts=orders[].status
sorts=orders[].items[].sku
```

ถ้าต้องการ sort แบบนี้ แนะนำให้ expose field สำหรับ sort โดยตรงใน read model เช่น

- `first_tag`
- `latest_order_status`
- `max_order_item_amount`

แล้วค่อยใส่ `[Sieve(CanSort = true)]` ที่ field นั้น

## Escaping

ถ้าค่า value มีอักขระพิเศษที่ชน syntax ให้ escape ด้วย `\`

ตัวอย่าง:

```text
filters=display_name==Alice\, Prime
filters=code==A\|B
filters=name==\[demo\]
filters=title==Hello \(Preview\)
filters=value==C:\\Temp
```

## Frontend Example

```text
GET /api/v1/users?page=1&page_size=20&filters=(profile.city==Bangkok,tags[]==vip)||orders[].items[].sku==SKU-002&sorts=profile.rank,-created_at&search=bangkok
```

## Provider Notes

- scalar และ nested object ทำงานได้ตรงไปตรงมาทั้ง in-memory LINQ และ EF Core
- collection filter ใช้ `Any(...)`
- nested collection ของ navigation entity โดยทั่วไป translate ได้ดีใน EF Core
- primitive collection เช่น `string[]`, `List<string>` อาจขึ้นกับ database provider และวิธี map field นั้น

## Recommended Modeling

- annotate เฉพาะ field ที่ตั้งใจเปิดให้ query
- ถ้าต้องการ query path ลึก ๆ ให้ annotate ที่ leaf property
- ถ้าต้องการ sort จาก collection ให้สร้าง read-model field ใหม่แทนการ sort ตรงบน collection
- ถ้าจะใช้ query string แบบซับซ้อนจาก frontend ให้ประกอบ string ผ่าน helper แทนการต่อ string เอง
