# Configuration

เอกสารนี้อธิบายระบบ config ของ solution แบบสำหรับ developer ใหม่ที่ต้องเปิดโปรเจ็กต์ครั้งแรกแล้วหาว่า “ค่าอะไรอยู่ที่ไหน”, “อะไรควรแก้ตรงไหน”, และ “อะไรห้ามเก็บใน repo”

## 1. หลักคิดของระบบ config

เป้าหมายของโครง config นี้คือ:

- แยก `ConnectionStrings` ออกจาก config หมวดอื่น
- ไม่เก็บ secret จริงใน `Configurations`
- ให้ runtime และ `dotnet ef` ใช้กติกาเดียวกัน
- ให้ config ของแต่ละ concern แยกเป็นหมวด

## 2. ไฟล์อยู่ตรงไหน

```text
Neza.Api/
  appsettings.json
  appsettings.Local.json
  appsettings.Development.json
  appsettings.Staging.json
  Configurations/
    Setting.json
    Cors/
      Local.json
      Development.json
      Staging.json
    Caching/
      Local.json
      Development.json
      Staging.json
    Databases/
      Local.json
      Development.json
      Staging.json
    JWT/
      Local.json
      Development.json
      Staging.json
    Localization/
      Local.json
      Development.json
      Staging.json
    Logger/
      Local.json
      Development.json
      Staging.json
    MultiTenancy/
      Local.json
      Development.json
      Staging.json
    OpenApi/
      Local.json
      Development.json
      Staging.json
    Outbox/
      Local.json
      Development.json
      Staging.json
    Runtime/
      Local.json
      Development.json
      Staging.json
    Security/
      Local.json
      Development.json
      Staging.json
```

## 3. อะไรควรอยู่ที่ไหน

### `appsettings.{Environment}.json`

ใช้สำหรับ:

- `ConnectionStrings`
- host-level settings ที่ควรอยู่ใน appsettings chain

ตัวอย่างจริงจาก `appsettings.Local.json`:

```json
{
  "ConnectionStrings": {
    "WriteDb": "Host=localhost;Port=5432;Database=neza_write;Username=postgres;Password=1234",
    "ReadDb": "Host=localhost;Port=5432;Database=neza_read;Username=postgres;Password=1234",
    "OutboxDb": "Host=localhost;Port=5432;Database=neza_outbox;Username=postgres;Password=1234"
  }
}
```

### `Configurations/Setting.json`

ใช้สำหรับค่ากลางของแอปที่ไม่ควรไปปนกับ connection strings

### `Configurations/<Category>/{Environment}.json`

ใช้สำหรับแยก concerns เช่น:

- databases runtime tuning
- CORS / allowed origins
- JWT settings
- security / Kestrel
- multi-tenancy
- logging

## 4. Loading Order

`ConfigurationFileLoader` โหลดค่าตามลำดับนี้:

1. `appsettings.json`
2. `appsettings.{Environment}.json`
3. `Configurations/Setting.json`
4. `Configurations/*/Shared.json` หรือ `Default.json` ถ้ามี
5. `Configurations/*/{Environment}.json`
6. environment variables
7. user secrets
8. command line arguments

นั่นหมายความว่า:

- ค่าใน `Configurations/.../Local.json` override ค่ากลางได้
- environment variables override ค่าจากไฟล์ได้
- command line arguments override ได้มากที่สุด

## 5. Environment Resolution

host และ tooling ใช้ลำดับเดียวกัน:

1. `--environment` หรือ `--env`
2. `DOTNET_ENVIRONMENT`
3. `ASPNETCORE_ENVIRONMENT`
4. fallback เป็น `Development`

ตัวอย่าง:

```powershell
dotnet run --project Neza.Api\Neza.Api.csproj -- --environment Staging
```

หรือ:

```powershell
$env:ASPNETCORE_ENVIRONMENT="Local"
dotnet run --project Neza.Api\Neza.Api.csproj --launch-profile https
```

## 6. Secret Policy

กติกาสำคัญ:

- ห้ามใส่ JWT signing key จริงลง repo
- ห้ามใส่ production password ลง `Configurations`
- ห้ามใส่ API keys จริงลง `Setting.json`

ให้ inject ผ่าน:

- environment variables
- user secrets
- secret manager ของ platform

ตัวอย่าง:

```powershell
$env:Jwt__Key="replace-with-a-real-key"
$env:ConnectionStrings__WriteDb="Host=postgres;Database=neza_write;Username=app;Password=secret"
```

## 7. ตัวอย่าง config สำคัญ

### Databases

ตัวอย่างจริงจาก `Configurations/Databases/Local.json`:

```json
{
  "Databases": {
    "Runtime": {
      "EnableDetailedErrors": true,
      "EnableSensitiveDataLogging": false,
      "EnableRetryOnFailure": true,
      "MaxRetryCount": 5,
      "MaxRetryDelaySeconds": 10,
      "CommandTimeoutSeconds": 30,
      "MaxBatchSize": 128
    },
    "Write": {
      "Provider": "PostgreSql",
      "ConnectionStringName": "WriteDb"
    },
    "Read": {
      "Provider": "PostgreSql",
      "ConnectionStringName": "ReadDb"
    },
    "Outbox": {
      "Provider": "PostgreSql",
      "ConnectionStringName": "OutboxDb"
    }
  },
  "DatabaseMigrations": {
    "ApplyOnStartup": true,
    "ExitAfterApply": false,
    "Targets": [ "write", "read", "outbox" ]
  }
}
```

### MultiTenancy

ตัวอย่างจริงจาก `Configurations/MultiTenancy/Local.json`:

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

### Security

ตัวอย่างจริงจาก `Configurations/Security/Local.json`:

```json
{
  "ErrorDetails": true,
  "AllowedHosts": "*",
  "Kestrel": {
    "Certificates": {
      "Default": {
        "Path": "../ext/_wildcard.lvh.me+1.pem",
        "KeyPath": "../ext/_wildcard.lvh.me+1-key.pem"
      }
    }
  }
}
```

### CORS

ตัวอย่างจริงจาก `Configurations/Cors/Local.json`:

```json
{
  "Cors": {
    "Enabled": true,
    "AllowedOrigins": [
      "https://localhost:7114",
      "http://localhost:5063",
      "https://app.lvh.me:7114",
      "http://app.lvh.me:5063",
      "137.125.10.55",
      "https://*.mydomain.com:888",
      "http://*.secondm.com",
      "https://*dev*.thirdm.com:999",
      "http://fe-*.fourthm.com",
      "http://*-dev.fourthm.com",
      "https://*.dev.fifthm.com:777",
      "http://123.100.30.20"
    ]
  }
}
```

`AllowedOrigins` รองรับรูปแบบเหล่านี้:

- global wildcard ทั้งหมด: `*`
- exact origin แบบเต็ม: `https://localhost:7114`
- exact domain/IP พร้อม scheme แต่ไม่ใส่ port: `https://aa.bb.com`, `http://123.100.30.20`
- exact host/IP แบบไม่ใส่ scheme: `137.125.10.55`, `example.com`
- wildcard ใน hostname ได้ทุกตำแหน่ง: `https://*.mydomain.com:888`, `https://*dev*.thirdm.com:999`, `http://fe-*.fourthm.com`, `http://*-dev.fourthm.com`
- host + port โดยไม่ใส่ scheme ก็ใช้ได้: `example.com:8080`

กติกาการ match:

- ถ้าใส่ `*` เพียงตัวเดียว จะถือว่า allow ทุก valid origin ที่ browser ส่งมา
- ถ้าใส่ `scheme` มา เช่น `http://` หรือ `https://` จะ match เฉพาะ scheme นั้น
- ถ้าไม่ใส่ `scheme` จะถือว่า match ได้ทุก scheme
- ถ้าใส่ `port` มา จะ match เฉพาะ port นั้น
- ถ้าใส่ `scheme` แต่ไม่ใส่ `port` จะถือว่า match เฉพาะ default port ของ scheme นั้น
  ตัวอย่าง: `http://www.ggg.com` จะ match `http://www.ggg.com` แต่ไม่ match `http://www.ggg.com:8080`
- ถ้าไม่ใส่ทั้ง `scheme` และ `port` จะถือว่า match host/IP นั้นได้ทุก scheme และทุก port
  ตัวอย่าง: `137.125.10.55` จะ match ทั้ง `http://137.125.10.55` และ `https://137.125.10.55:8443`
- path, query string, และ fragment ไม่ถูกใช้ในการ match เพราะ CORS origin ใช้แค่ `scheme + host + port`

ตัวอย่างที่ match:

- `https://api.mydomain.com:888` ตรงกับ `https://*.mydomain.com:888`
- `https://mydevbox.thirdm.com:999` ตรงกับ `https://*dev*.thirdm.com:999`
- `http://fe-app.fourthm.com` ตรงกับ `http://fe-*.fourthm.com`
- `http://web-dev.fourthm.com` ตรงกับ `http://*-dev.fourthm.com`
- `https://tenant.dev.fifthm.com:777` ตรงกับ `https://*.dev.fifthm.com:777`
- `https://anything.anywhere:9443` ตรงกับ `*`

ตัวอย่างที่ไม่ match:

- `https://api.mydomain.com:889` ไม่ตรงกับ `https://*.mydomain.com:888`
- `https://foo.secondm.com` ไม่ตรงกับ `http://*.secondm.com`
- `http://fe-app.fourthm.com:9000` ไม่ตรงกับ `http://fe-*.fourthm.com`
- `not-an-origin` ไม่ตรงกับ `*` เพราะไม่ใช่ valid absolute origin

ข้อควรระวัง:

- `*` กว้างที่สุดและควรใช้เฉพาะ environment ที่ตั้งใจเปิดรับทุก origin จริง ๆ
- ถ้าระบบมี `AllowCredentials = true` ควรใช้ `*` อย่างระมัดระวังมาก เพราะ browser จะยอมส่ง credential จาก origin ใดก็ได้ที่ policy อนุญาต

## 8. Local Development ด้วย `api.lvh.me`

solution นี้รองรับ local wildcard host สำหรับ multi-tenancy

### สร้าง cert

```powershell
.\ext\mkcert.exe -install
.\ext\mkcert.exe "*.lvh.me" lvh.me
```

### รันแอป

```powershell
dotnet run --project Neza.Api\Neza.Api.csproj --launch-profile https
```

### ทดสอบ

```text
https://api.lvh.me:7224/scalar
https://api.lvh.me:7224/api/v1/users
https://acme.lvh.me:7224/api/v1/...
```

## 9. Local กับ Development ต่างกันอย่างไร

### `Local`

เหมาะกับ:

- dev machine ของตัวเอง
- local HTTPS
- `lvh.me`
- local DB / local infra

### `Development`

เหมาะกับ:

- team shared dev environment
- pipeline/test environments ที่ยังไม่ใช่ staging

## 10. Checklist เวลาเพิ่ม config ใหม่

เมื่อเพิ่ม feature ใหม่:

1. ตัดสินใจว่าเป็น `ConnectionStrings`, `Setting.json` หรือ `Configurations/<Category>`
2. ถ้ามี secret อย่า commit ลง repo
3. ตั้งชื่อ section ให้ reusable ถ้ามีโอกาสใช้ข้าม project
4. ถ้าเป็น runtime capability ให้ bind เป็น strongly typed options
5. ถ้า feature มีผลกับ operation ให้เพิ่มตัวอย่าง config ลง docs
