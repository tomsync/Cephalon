# Module Rollout Roadmap

เอกสารนี้สรุปลำดับการ implement module สำหรับ business suite ของ Cephalon ว่าควรทำอะไรก่อน-หลัง โดยอิงจาก:

- dependency ระหว่าง module
- time-to-value สำหรับ tenant ชุดแรก
- ความเสี่ยงของ data model
- ความพร้อมของ Core foundation ที่มีอยู่แล้ว

เอกสารนี้ตั้งใจให้เป็น “ลำดับการลงมือ” ไม่ใช่แค่รายการ module

## 1. หลักในการจัดลำดับ

ลำดับถูกวางตามกติกา 4 ข้อ:

1. foundation ก่อน flow ธุรกิจ
2. master data ก่อน transaction
3. stock foundation ก่อน warehouse/process ลึก
4. finance และ reporting ทำหลัง operational flow เริ่มนิ่งแล้ว

## 2. Step-by-Step Order

### Step 1: `platform`

เป้าหมาย:

- tenant lifecycle
- tenant domains
- tenant routing
- tenant module subscription
- plan / tier / capability flags

เหตุผลที่มาก่อน:

- ทุก module อื่นผูกกับ tenant และ capability gating
- เป็นจุดกำหนด shared vs dedicated DB

### Step 2: `identity`

เป้าหมาย:

- platform user
- tenant membership
- tenant admin
- role / permission
- session / auth / audit identity

เหตุผลที่มาก่อน:

- user อยู่หลาย tenant ได้
- module อื่นทั้งหมดต้องใช้สิทธิ์และ actor context

### Step 3: `catalog`

เป้าหมาย:

- product / material / service / bundle definition
- UOM
- barcode / SKU
- pricing baseline
- tax classification

เหตุผลที่มาก่อน:

- เป็น master data กลางของ inventory, sales, procurement, manufacturing, service

### Step 4: `crm`

เป้าหมาย:

- customer
- supplier contact baseline
- account / contact / segmentation
- customer interaction timeline

เหตุผลที่มาก่อน:

- sales, marketing, service และ finance ใช้ customer master ร่วมกัน

### Step 5: `calendar`

เป้าหมาย:

- business calendar
- appointment calendar
- holiday / working day
- external sync foundation

เหตุผลที่มาก่อน:

- service, HR, marketing campaign, และ future scheduling ต้องใช้ร่วมกัน

### Step 6: `project_management`

เป้าหมาย:

- project
- project template
- milestone
- task / issue / checklist
- resource assignment
- time entry
- project budget baseline

เหตุผลที่มาก่อน:

- ใช้ได้กับแทบทุกประเภทธุรกิจตั้งแต่ service, internal operation, implementation, marketing campaign, event, ไปจนถึง production initiative
- ต้องมี user/team และ calendar foundation ก่อน
- ช่วยให้ tenant เริ่มบริหารงานแบบ project-based ได้ แม้ยังไม่เปิด stock module

### Step 7: `inventory`

เป้าหมาย:

- stock ledger
- reservation
- lot / serial / expiry
- inventory balance read model

เหตุผลที่มาก่อน:

- เป็นหัวใจของ stock system
- warehouse, procurement, manufacturing, sales fulfillment ต้องพึ่ง inventory ก่อน

### Step 8: `warehouse`

เป้าหมาย:

- warehouse
- storage zone
- storage bin
- receiving / putaway / transfer / pick / pack

เหตุผลที่มาก่อน:

- ทำให้ inventory มี physical model จริง
- รองรับ multi-warehouse ตั้งแต่แรก

### Step 9: `sales`

เป้าหมาย:

- quotation
- sales order
- return
- fulfillment request

เหตุผลที่มาก่อน:

- เป็นแกน revenue flow ที่ทั้ง POS และ commerce ต่อได้

### Step 10: `payments`

เป้าหมาย:

- payment method
- payment authorization
- capture / partial capture
- void / refund
- settlement / reconciliation hook
- payment fee / gateway charge baseline

เหตุผลที่มาหลัง sales:

- payment ต้องผูกกับ order / receivable / refund flow ที่ชัดก่อน
- POS, commerce, delivery COD reconciliation และ finance จะ reuse payment capability ร่วมกัน

### Step 11: `pos`

เป้าหมาย:

- cashier session
- retail sale
- quick payment
- in-store return

เหตุผลที่มาก่อน:

- ให้ tenant กลุ่มหน้าร้านเริ่มใช้ระบบได้เร็ว
- reuse sales + inventory + warehouse ทันที

### Step 12: `commerce`

เป้าหมาย:

- ecommerce / online order
- marketplace / social commerce order import
- promotion usage hook
- payment status

เหตุผลที่มาก่อน:

- reuse sales engine เดิม
- เพิ่ม omnichannel โดยไม่แตก order model

### Step 13: `procurement`

เป้าหมาย:

- purchase request
- purchase order
- goods receipt
- supplier return

เหตุผลที่ตามหลัง sales:

- ถ้าทำ inventory + warehouse + sales ก่อน จะเห็น stock gaps จริงเร็ว
- procurement จะถูกออกแบบจาก movement จริง ไม่ใช่จากสมมติฐาน

### Step 14: `logistics`

เป้าหมาย:

- shipment planning
- dispatch
- route / stop
- driver / vehicle

เหตุผลที่ตามหลัง sales/warehouse:

- ต้องรู้ source stock location และ fulfillment flow ก่อน

### Step 15: `delivery`

เป้าหมาย:

- last-mile delivery task
- proof of delivery
- return to sender
- delivery exception

เหตุผลที่ตามหลัง logistics:

- delivery เป็น specialization ของ shipment execution

### Step 16: `marketing`

เป้าหมาย:

- campaign
- promotion engine
- coupon
- loyalty trigger
- audience segmentation
- customer journey / automation
- referral / affiliate
- campaign budget / spend tracking
- attribution / conversion tracking
- subscription / consent preference
- channel connector hooks

เหตุผลที่มาหลัง CRM และ sales:

- ต้องมี customer data และ channel order flow ก่อน
- จะได้ออกแบบ promotion engine จากของจริง ไม่ใช่ทำแยกโดด

### Step 17: `manufacturing`

เป้าหมาย:

- BOM / recipe
- routing
- work order
- production issue / output

เหตุผลที่มาหลัง inventory/warehouse/procurement:

- manufacturing ต้องใช้ material ledger และ warehouse staging จริง

### Step 18: `service`

เป้าหมาย:

- service catalog
- appointment
- technician/resource assignment
- service order

เหตุผลที่มาหลัง calendar/CRM:

- service ใช้ customer + schedule + resource coordination พร้อมกัน

### Step 19: `hr`

เป้าหมาย:

- employee
- attendance
- shift
- leave
- lateness / overtime

เหตุผลที่มาช่วงหลัง:

- แม้สำคัญ แต่ไม่ใช่ hard dependency ของ stock core
- สามารถ reuse identity + calendar + service resource model ได้

### Step 20: `finance`

เป้าหมาย:

- GL
- AR/AP
- tax engine / tax rules
- VAT / GST / sales tax / withholding tax
- tax
- cash/bank
- payment reconciliation
- landed cost / production cost / service cost
- costing / valuation

เหตุผลที่มาหลัง operational modules:

- ต้องรู้ transaction patterns จริงจาก sales, procurement, manufacturing, service ก่อน
- ช่วยลด rework เรื่อง posting rules

### Step 21: `reporting`

เป้าหมาย:

- KPI dashboard
- operational analytics
- management reports
- cross-module reporting

เหตุผลที่มาสุดท้าย:

- reporting ที่ดีควรอิง event/model จริงจาก module ที่นิ่งแล้ว
- ลดการแก้ report schema ซ้ำหลายรอบ

## 3. Recommended Phase Groups

### Phase 1: SaaS Foundation

- `platform`
- `identity`

### Phase 2: Shared Master Data

- `catalog`
- `crm`
- `calendar`
- `project_management`

### Phase 3: Stock Foundation

- `inventory`
- `warehouse`

### Phase 4: Revenue Channels

- `sales`
- `payments`
- `pos`
- `commerce`

### Phase 5: Supply And Fulfillment

- `procurement`
- `logistics`
- `delivery`
- `marketing`

### Phase 6: Production And Service Operations

- `manufacturing`
- `service`

### Phase 7: Corporate Backoffice

- `hr`
- `finance`
- `reporting`

## 4. Dependency View

| module | hard dependencies |
|---|---|
| `platform` | - |
| `identity` | `platform` |
| `catalog` | `platform` |
| `crm` | `platform` |
| `calendar` | `platform` |
| `project_management` | `identity`, `calendar` |
| `inventory` | `catalog` |
| `warehouse` | `inventory` |
| `sales` | `catalog`, `crm` |
| `payments` | `sales` |
| `pos` | `sales`, `payments` |
| `commerce` | `sales`, `payments` |
| `procurement` | `catalog`, `inventory`, `warehouse` |
| `logistics` | `sales`, `inventory`, `warehouse` |
| `delivery` | `logistics` |
| `marketing` | `crm` |
| `manufacturing` | `catalog`, `inventory`, `warehouse` |
| `service` | `catalog`, `crm`, `calendar` |
| `hr` | `platform` |
| `finance` | `platform` |
| `reporting` | `platform` |

## 5. ถ้าจะเริ่มลง code จริง พรุ่งนี้ควรเริ่มจากอะไร

ลำดับแนะนำสำหรับ implementation slice แรก:

1. `platform`
   - tenant module subscription
   - plan/capability rules
2. `identity`
   - platform user
   - tenant membership
   - tenant-scoped roles
3. `project_management`
   - project
   - task
   - assignee
   - milestone
4. `catalog`
   - unified item/service/material model
5. `inventory`
   - stock ledger
6. `warehouse`
   - warehouse/zone/bin

ถ้า 6 อย่างนี้นิ่ง ระบบจะพร้อมให้ต่อ `sales`, `payments`, `pos`, `commerce`, `procurement`, `logistics`, `service` ได้แบบไม่ต้องทุบ model ใหม่รอบใหญ่
