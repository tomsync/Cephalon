# Warehouse And Stock SaaS Architecture

เอกสารนี้ออกแบบระบบ `Warehouse + Stock + Project Management + Payments + POS + Logistics + Manufacturing + Service + CRM + HR + Finance + Calendar` สำหรับ Cephalon ในฐานะ SaaS platform แบบ multi-tenant ที่เปิด/ปิด module ต่อ tenant ได้ และรองรับทั้งธุรกิจขนาดเล็กจนถึงองค์กรที่ต้องการหลายคลัง, หลายช่องทางขาย, หลาย line ผลิต และหลายทีมงาน

## 1. เป้าหมายของระบบ

ระบบนี้ต้องรองรับ:

- สินค้าทุกประเภท
- วัตถุดิบทุกประเภท
- สินค้า, บริการ, ชุดสินค้า, วัตถุดิบ, สินค้าผลิต, สินค้าฝากขาย, สินค้าดิจิทัล
- POS, online, marketplace, delivery, B2B sales
- procurement, receiving, replenishment, stock transfer
- manufacturing, subcontract, recipe, BOM, line ผลิต, by-product, scrap
- logistics, route planning, shipment, dispatch, proof of delivery, return
- service order, appointment, technician/resource scheduling
- HR, attendance, shift, leave, overtime, lateness
- finance/accounting, AR/AP, tax, GL, cost allocation
- payments, authorization, capture, refund, settlement, reconciliation
- tax engine, VAT/GST/sales tax/withholding tax
- landed cost, inventory cost, production cost, service cost
- CRM, lead, customer profile, campaign, loyalty
- calendar sync ไป Google Calendar, Outlook หรือ provider อื่น
- tenant เปิดใช้เฉพาะบางระบบได้
- tenant เดียวมีหลาย warehouse ได้
- user คนเดียวอยู่ได้หลาย tenant
- role/permission กลาง และ tenant ปรับเองได้

## 2. หลักคิดเชิงสถาปัตยกรรม

### 2.1 Modular SaaS ก่อน Monolith ธุรกิจ

ระบบต้องถูกออกแบบเป็น `modular business suite` ไม่ใช่ ERP ก้อนเดียวแข็ง ๆ โดยแต่ละ tenant สามารถ subscribe เฉพาะ module ที่ต้องการ

module กลางที่แนะนำ:

- `platform`
- `identity`
- `catalog`
- `project_management`
- `inventory`
- `warehouse`
- `procurement`
- `sales`
- `payments`
- `pos`
- `commerce`
- `marketing`
- `delivery`
- `logistics`
- `manufacturing`
- `service`
- `crm`
- `hr`
- `finance`
- `calendar`
- `reporting`

### 2.2 Shared Master Data + Bounded Context

master data บางชุดต้องเป็น shared capability ที่ทุก module ใช้ร่วมกัน:

- organization / branch
- customer / supplier / partner
- item / service / material catalog
- unit of measure
- tax profile
- price list
- warehouse / location
- employee / resource
- contact / address
- calendar / holiday

แต่ transactional data ต้องแยกตาม bounded context ชัดเจน

### 2.3 Stock เป็น Ledger ก่อน Summary

ระบบ stock ที่ยืดหยุ่นจริงควรใช้แนวคิด:

- `stock_transaction` เป็น immutable ledger
- `inventory_balance` เป็น read model / summary
- ทุก movement เกิดจาก business document ที่ trace กลับได้

ห้ามแก้ยอด stock ตรง ๆ โดยไม่ผ่าน movement document

### 2.4 Optional Capability ต่อ Tenant

บาง tenant ใช้แค่ POS
บาง tenant ใช้แค่บริการ
บาง tenant ใช้คลัง + logistics + finance เต็มรูปแบบ

ดังนั้นทุก module ต้อง:

- เปิด/ปิดได้
- validate dependency ได้
- degrade gracefully เมื่อ module ที่เกี่ยวข้องไม่ถูกเปิด

## 3. Tenant And Subscription Model

### 3.1 Tenant ประเภทที่ควรรองรับ

- single shop
- restaurant / cafe
- retail chain
- wholesaler / distributor
- warehouse operator
- manufacturer
- service business
- omnichannel business

### 3.2 User อยู่ได้หลาย Tenant

แนะนำแยก identity ออกเป็น 2 ชั้น:

- `platform_user`
  - ตัวตนกลางของผู้ใช้ทั้งระบบ
- `tenant_membership`
  - ความเป็นสมาชิกของผู้ใช้งานในแต่ละ tenant

โครงหลัก:

- `platform_user`
- `tenant_membership`
- `tenant_role_assignment`
- `tenant_permission_override`

ผลลัพธ์คือ user คนเดียวสามารถ:

- อยู่หลาย tenant
- มี role ไม่เหมือนกันในแต่ละ tenant
- switch tenant context ได้

### 3.3 Tenant Admin

ทุก tenant ควรมีอย่างน้อย:

- `tenant_owner`
- `tenant_admin`

และควรแยกจาก `platform_admin`

### 3.4 Module Subscription ต่อ Tenant

tenant ควรมี subscription/capability matrix เช่น:

| module | enabled | plan | notes |
|---|---:|---|---|
| inventory | true | pro | ใช้ stock ledger |
| warehouse | true | pro | ใช้หลายคลัง |
| manufacturing | false | none | ยังไม่เปิด |
| finance | true | enterprise | เปิด GL และ cost center |

ค่าที่ควรเก็บ:

- `module_key`
- `enabled`
- `plan_code`
- `effective_from`
- `effective_until`
- `configuration_json`

## 4. Bounded Contexts ที่แนะนำ

### 4.1 Platform Context

รับผิดชอบ:

- tenant lifecycle
- tenant domains
- tenant database routing
- tenant module subscription
- billing integration ในอนาคต

### 4.2 Identity And Access Context

รับผิดชอบ:

- platform users
- tenant memberships
- tenant roles
- tenant permissions
- policy templates
- audit trail การเปลี่ยนสิทธิ์

### 4.3 Catalog Context

รับผิดชอบ:

- item definition
- service definition
- material definition
- bundle / kit
- variant / option
- barcode / SKU / GTIN
- UOM conversion
- price list
- tax class

### 4.4 Inventory Context

รับผิดชอบ:

- stock ledger
- inventory balance
- reservation / allocation
- lot / batch / serial
- expiry
- stock status
- cycle count / stock adjustment

### 4.5 Warehouse Context

รับผิดชอบ:

- warehouse structure
- receiving
- putaway
- picking
- packing
- transfer
- replenishment
- container / pallet / LPN

### 4.6 Procurement Context

รับผิดชอบ:

- purchase requisition
- purchase order
- supplier receipt
- supplier return
- landed cost

### 4.7 Sales Context

รับผิดชอบ:

- quotation
- sales order
- fulfillment request
- invoicing trigger
- cancellation / return

### 4.8 POS Context

รับผิดชอบ:

- in-store cart
- cashier session
- till / shift
- payment split
- quick sale / return
- offline-safe posting strategy

### 4.9 Payments Context

รับผิดชอบ:

- payment method
- payment intent / authorization
- capture / partial capture
- void
- refund
- settlement
- gateway / provider integration
- payment fee / charge
- payment reconciliation hook

### 4.10 Commerce Context

รับผิดชอบ:

- ecommerce storefront / headless commerce
- online storefront orders
- marketplace orders
- social commerce orders
- channel sync
- payment status
- promotion / coupon

### 4.11 Logistics And Delivery Context

รับผิดชอบ:

- shipment planning
- dispatch
- route / stop
- consignment
- driver / vehicle assignment
- proof of delivery
- reverse logistics

### 4.12 Manufacturing Context

รับผิดชอบ:

- BOM / recipe
- routing
- work center / production line
- work order
- material issue
- finished goods receipt
- by-product
- scrap
- subcontract manufacturing

### 4.13 Service Context

รับผิดชอบ:

- service catalog
- service package
- appointment
- service order
- technician/resource assignment
- field service / onsite service
- recurring service

### 4.14 CRM Context

รับผิดชอบ:

- lead
- opportunity
- customer account
- contact
- promotion audience base
- loyalty customer base
- campaign
- loyalty / segmentation
- sales pipeline

### 4.15 Marketing Context

รับผิดชอบ:

- campaign
- promotion engine
- coupon
- loyalty trigger
- audience selection
- audience segmentation
- customer journey / automation flow
- referral / affiliate program
- reward point / loyalty wallet rule
- campaign budget / spend tracking
- attribution / conversion tracking
- subscription preference / consent preference
- channel message orchestration
- channel connector hooks for email / SMS / LINE / push / ad platform
- automation hooks

หมายเหตุ:

- `marketing` เป็นแกนกลางของ promotion/coupon/loyalty rules
- `commerce`, `pos`, และ `sales` เป็นจุดที่ consume promotion rules ไปใช้งานจริง
- `crm` เป็น owner ของ customer master, lead, contact, และ account data
- `marketing` ใช้ข้อมูลจาก `crm` เพื่อทำ segment, campaign, automation, และ attribution
- ถ้าต้องรองรับ marketing หลายรูปแบบ ควรเพิ่ม channel adapters แยกจาก marketing core แทนการยัด provider-specific logic ไว้ใน domain เดียว

### 4.16 Project Management Context

รับผิดชอบ:

- project
- project template
- milestone
- task / issue / checklist
- dependency / blocker
- assignee / team assignment
- time entry
- budget / progress baseline
- customer-facing project linkage
- internal / external project workflow

### 4.17 HR Context

รับผิดชอบ:

- employee profile
- attendance
- shift roster
- leave
- lateness
- overtime
- payroll handoff

### 4.18 Finance Context

รับผิดชอบ:

- chart of accounts
- journal
- AR/AP
- tax engine
- tax rule / tax code
- VAT / GST / sales tax / withholding tax
- cash / bank
- payment settlement reconciliation
- invoice / credit note / debit note
- cost center / profit center
- landed cost
- inventory cost
- production cost
- service cost
- tax posting
- inventory valuation

### 4.19 Calendar Context

รับผิดชอบ:

- internal calendar
- appointment slots
- work schedule
- sync tokens
- external provider integration

## 5. Unified Master Data Model

เพื่อรองรับสินค้าทุกประเภท แนะนำให้ใช้ `catalog_item` เป็น root กลาง แล้วแยก behavior ด้วย `item_kind`

ตัวอย่าง `item_kind`:

- `stock_product`
- `non_stock_product`
- `raw_material`
- `semi_finished_good`
- `finished_good`
- `service`
- `bundle`
- `digital_product`
- `asset`
- `consignment_item`

field กลางที่ควรมี:

- `id`
- `tenant_id`
- `item_code`
- `name`
- `display_name`
- `item_kind`
- `tracking_mode`
- `inventory_policy`
- `valuation_method`
- `default_uom`
- `sellable`
- `purchasable`
- `manufacturable`
- `serviceable`
- `active`

รายละเอียดเฉพาะแยกออกเป็น extension tables/documents เช่น:

- `catalog_item_variant`
- `catalog_item_barcode`
- `catalog_item_price`
- `catalog_item_tax_profile`
- `catalog_item_service_profile`
- `catalog_item_manufacturing_profile`
- `catalog_item_inventory_profile`

## 6. Warehouse Model มาตรฐานสามชั้น

ค่า default ที่แนะนำคือ 3 ชั้น:

1. `warehouse`
2. `storage_zone`
3. `storage_bin`

และ optional ชั้นเสริม:

- `container` / `pallet` / `LPN`

### 6.1 Warehouse

ใช้แทนคลังระดับธุรกิจ:

- main warehouse
- dark store
- store backroom
- production warehouse
- raw material warehouse
- consignment warehouse

### 6.2 Storage Zone

ใช้แบ่งพื้นที่เชิงปฏิบัติการ:

- receiving
- quarantine
- picking
- packing
- cold room
- damage
- bulk
- production staging

### 6.3 Storage Bin

location ที่ละเอียดพอสำหรับ stock placement:

- rack/bin/shelf
- floor slot
- cold slot
- handover location

ข้อดีของ model นี้:

- ใช้ได้ทั้งร้านเล็กและคลังใหญ่
- รองรับ WMS ในอนาคต
- ทำ reporting ได้ชัด

## 7. Inventory Model

### 7.1 Ledger Entities

entity หลัก:

- `stock_transaction`
- `stock_transaction_line`
- `stock_reservation`
- `inventory_balance`
- `inventory_lot`
- `inventory_serial`
- `stock_count_document`
- `stock_adjustment_document`

### 7.2 Movement Types ที่ควรมี

- `receipt`
- `issue`
- `transfer_out`
- `transfer_in`
- `reservation`
- `release_reservation`
- `pick`
- `pack`
- `ship`
- `delivery_confirm`
- `return_in`
- `return_out`
- `production_issue`
- `production_output`
- `scrap`
- `adjustment_gain`
- `adjustment_loss`

### 7.3 Stock Status

- `available`
- `reserved`
- `picked`
- `in_transit`
- `quarantine`
- `damaged`
- `expired`
- `blocked`

### 7.4 Inventory Policies

- allow_negative
- no_negative
- reservation_required
- lot_tracking
- serial_tracking
- expiry_tracking

## 8. Sales And Fulfillment

ทุกช่องทางขายควรลงที่ `sales order domain` กลาง แล้วค่อยแตก channel-specific behavior

### 8.1 Channel Types

- `pos`
- `web`
- `marketplace`
- `phone_order`
- `field_sale`
- `b2b`

### 8.2 Unified Sales Flow

1. create order
2. validate inventory/service capacity
3. reserve stock หรือ reserve resource
4. payment authorization/capture
5. create fulfillment task
6. ship / deliver / perform service
7. invoice / recognize revenue

## 9. Logistics And Delivery

entity หลักที่แนะนำ:

- `shipment_order`
- `shipment_package`
- `dispatch_batch`
- `route_plan`
- `route_stop`
- `vehicle`
- `driver`
- `delivery_task`
- `proof_of_delivery`
- `delivery_exception`

event ที่ควรมี:

- `shipment_dispatched`
- `shipment_loaded`
- `out_for_delivery`
- `delivered`
- `delivery_failed`
- `returned_to_sender`

## 10. Manufacturing

entity หลัก:

- `manufacturing_bom`
- `manufacturing_bom_line`
- `manufacturing_routing`
- `work_center`
- `production_line`
- `work_order`
- `work_order_material_issue`
- `work_order_output`
- `work_order_scrap`

flow หลัก:

1. plan demand
2. explode BOM
3. allocate raw materials
4. issue to line
5. record operation progress
6. receive finished goods
7. post costing

## 11. Service Model

บริการไม่ควรถูกบังคับให้เป็น stock

service context ควรรองรับ:

- one-time service
- recurring service
- onsite service
- booking-based service
- technician/resource-based service
- package service

entity หลัก:

- `service_definition`
- `service_package`
- `service_order`
- `service_appointment`
- `service_resource`
- `service_checklist`

## 12. Role And Permission Model

### 12.1 Global Policy Template

platform ควรมี permission catalog กลาง เช่น:

- `inventory.read`
- `inventory.adjust`
- `warehouse.transfer`
- `sales.create`
- `sales.cancel`
- `manufacturing.release`
- `crm.manage`
- `finance.post_journal`
- `hr.approve_leave`

### 12.2 Tenant Role Customization

tenant สามารถ:

- create role ของตัวเอง
- assign permission จาก catalog กลาง
- ปรับชื่อ role ให้เข้ากับธุรกิจตัวเอง

ตัวอย่าง role:

- `warehouse_manager`
- `store_keeper`
- `cashier`
- `delivery_dispatcher`
- `production_planner`
- `technician`
- `hr_manager`
- `finance_manager`

## 13. Integration Between Modules

module ต่าง ๆ ไม่ควร query ข้ามกันแบบแนบแน่นตลอดเวลา แต่ควรใช้:

- domain service ภายใน context
- integration events ระหว่าง context
- read model สำหรับ reporting/query รวม

ตัวอย่าง event flow:

- `sales_order_confirmed`
  - inventory reserve
  - logistics create shipment
  - finance create receivable
- `goods_received`
  - inventory increase
  - finance accrue AP
- `work_order_completed`
  - inventory FG increase
  - finance post production variance
- `service_completed`
  - finance recognize revenue
  - CRM update customer interaction timeline

## 14. Multi-Tenancy Strategy สำหรับระบบนี้

### 14.1 Control Plane

เก็บ:

- tenant
- tenant domains
- tenant database routes
- tenant module subscriptions
- plan/tier metadata

### 14.2 Tenant Data Plane

เก็บ business data ทั้งหมดของ tenant:

- catalog
- stock
- warehouse
- sales
- crm
- hr
- finance

### 14.3 Shared Vs Dedicated Database

เริ่มต้นควรออกแบบให้ทุก bounded context รองรับ:

- shared DB
- dedicated DB

แต่ไม่จำเป็นต้องแยกทุก role ตั้งแต่วันแรก

แนว practical:

- phase แรก: shared write/read/outbox
- tenant ใหญ่: dedicated write/read/outbox
- search/analytics ค่อยแยกทีหลัง

## 15. Recommended Storage Strategy

### Relational Database

เหมาะเป็น source of truth หลักสำหรับ:

- orders
- stock
- warehouse
- finance
- hr
- crm
- appointments

### Document Store

เหมาะกับ:

- flexible service forms
- dynamic workflow payload
- external webhook payload
- integration snapshot

### Search Store

เหมาะกับ:

- global search
- order search
- CRM full-text
- catalog search

แต่ไม่ควรเป็น source of truth หลัก

## 16. Reporting And Analytics

แนะนำแยก 3 แบบ:

- operational query
- management dashboard
- analytics / BI export

read model ที่ควรมี:

- stock aging
- inventory valuation
- warehouse throughput
- order fulfillment SLA
- production efficiency
- delivery success rate
- technician utilization
- employee attendance summary
- customer lifetime value

## 17. Recommended Additional Systems

ควรมีเพิ่ม:

- audit trail ทุก document สำคัญ
- attachment/document management
- numbering/sequence service
- notification center
- workflow/approval engine
- webhook + integration hub
- import/export job
- background scheduler
- feature flags
- policy-based pricing/promotions

## 18. Cephalon Mapping

### ควรอยู่ใน `Cephalon.Core`

- tenant module subscription foundation
- permission catalog foundation
- calendar sync abstraction
- workflow/approval foundation
- integration event contracts
- scheduling primitives

### ควรอยู่ใน `Cephalon.Extensions`

- lightweight DTO helpers
- shared enums/models ที่ frontend ใช้ตรง ๆ
- reusable converters

### ควรอยู่ใน `Neza.*` หรือ app-specific project ใหม่

- warehouse domain
- inventory domain
- manufacturing domain
- crm domain
- hr domain
- finance domain

## 19. Suggested Implementation Phases

### Phase 1: SaaS Foundation

- tenant memberships
- tenant module subscriptions
- permission catalog
- tenant role customization
- branch / organization / address / contact master

### Phase 2: Catalog + Project Management + Sales + Payments + Basic Inventory

- project / task / milestone
- catalog item/service
- sales order
- payment authorization / capture / refund baseline
- POS
- stock ledger
- simple warehouse
- basic CRM customer

### Phase 3: Warehouse And Logistics

- warehouse 3 ชั้น
- receiving / transfer / picking / packing
- shipment / dispatch / delivery

### Phase 4: Manufacturing + Service

- BOM / routing / work order
- service catalog / appointment / service order

### Phase 5: HR + Finance + Deep CRM

- attendance / leave / shift
- GL / AR / AP / valuation
- CRM pipeline / campaign / loyalty

### Phase 6: Advanced Scale

- dedicated DB migration paths
- search projection
- BI pipeline
- marketplace/channel integrations

## 20. Recommendation Summary

ถ้าจะทำระบบนี้ให้ยืดหยุ่นจริงสำหรับ SaaS:

- ใช้ bounded contexts ชัดเจน
- ใช้ stock ledger แบบ immutable
- แยก catalog, inventory, warehouse, manufacturing, service ออกจากกัน
- ใช้ tenant module subscription เพื่อเปิด/ปิด capability
- ใช้ global permission catalog + tenant-custom roles
- ออกแบบ user ให้มี membership ได้หลาย tenant
- เริ่มจาก shared master data ก่อน แล้วค่อยเพิ่ม deep modules ทีละ phase

## 21. Assumptions ในเอกสารนี้

เอกสารนี้ตั้งสมมติฐานว่า:

- จะใช้ Cephalon เป็น reusable foundation ต่อ
- source of truth หลักยังเป็น relational DB
- event-driven integration ใช้ Wolverine + outbox เป็นแกน
- บาง module จะเป็น optional capability
- ต้องรองรับทั้งร้านเล็ก, chain store, manufacturer, service business

ถ้าทีมจะเลือก direction ที่ต่างจากนี้ เช่น:

- แยก microservices ตั้งแต่วันแรก
- ใช้ document DB เป็น primary store
- ให้ identity เป็น tenant-owned users อย่างเดียว

ควรทำ ADR แยกก่อนเริ่ม implementation จริง
