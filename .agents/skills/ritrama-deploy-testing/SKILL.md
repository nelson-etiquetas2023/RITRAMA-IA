---
name: ritrama-deploy-testing
description: Use when preparing, publishing, or adjusting a Ritrama2025 testing deploy to server RITRAMASRV01 with database RITRAMA2026-TESTING using Windows Integrated authentication and testing-mode UI/configuration.
---

# Ritrama Deploy Testing (RITRAMASRV01 / RITRAMA2026-TESTING)

## Overview

Reference for the **testing** deployment configuration of Ritrama2025: server `RITRAMASRV01`, database `RITRAMA2026-TESTING`, **Windows Integrated Security** (usuarios del sistema, sin script de contraseña), ambiente `Testing`, y señalización visual roja en login/modo.

## Environment / Configuration

- **Server:** `RITRAMASRV01`
- **Database:** `RITRAMA2026-TESTING`
- **Auth (app DB connection):** `Integrated Security=True` (Windows/system users). No startup script/password prompt required for DB connection.
  - El usuario de Windows que ejecute la app en el server debe tener permisos en SQL Server sobre `RITRAMA2026-TESTING`.
- **Ambiente:** `Testing`
- **Connection string (Testing):**
  `Server=RITRAMASRV01;Initial Catalog=RITRAMA2026-TESTING;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=15;`

### Config files
- `appsettings.json`: set `Ambiente` to `Testing` for a testing-ready publish; set `ConnectionStrings` and `ConnectionStringsEnvironment:Testing` to the string above.
- `appsettings.Testing.json`: keep aligned with the same Testing connection/environment values.
- `Program.cs` testing validation (`TryValidateTestingConnection` / `EsDestinoTestingValido`) must allow destination `RITRAMASRV01/RITRAMA2026-TESTING` with Integrated Security (or valid SQL auth) as implemented.

## UI behavior in Testing
- **Main:** `CrearPresentacionAmbiente` returns red for testing (`Color.Red`) so the environment banner and work-mode label (`LAB_MODE_RUN`) are red.
- **Login (`FrmLogin`)**: detects Testing ambiente and applies red theme (`UIStyle.Red`, title/labels/inputs/login accents red). Constructor accepts `(ISeguridadService, IConfiguration? configuration = null)`.

## Publish (binaries to carry to server)

```powershell
dotnet publish Ritrama2025.csproj -c Release -r win-x64 --self-contained true -o .\publish\testing-RITRAMA2025-TEST
```

- Output: `publish\testing-RITRAMA2025-TEST\`
- `Scripts\Deploy\**` and root `Scripts\*.sql` are copied to output/publish per project settings.

## Deploy utility scripts (run locally on RITRAMASRV01 via AnyDesk, `sqlcmd -E`)

- **Default admin user (`admin` / `admin`)**: `Scripts/Deploy/40_Crear_Usuario_Admin_Default.sql`
  ```powershell
  sqlcmd -S RITRAMASRV01 -d RITRAMA2026-TESTING -E -C -b -i 40_Crear_Usuario_Admin_Default.sql
  ```
  Idempotent: creates/resets admin (active, no first login), ensures Admin role/permissions.

- **Clean ALL data in testing DB**: `Scripts/Deploy/50_Limpiar_Datos_Testing.sql`
  ```powershell
  sqlcmd -S RITRAMASRV01 -d RITRAMA2026-TESTING -E -C -b -i 50_Limpiar_Datos_Testing.sql
  ```
  - Guarded to run only when `DB_NAME() = 'RITRAMA2026-TESTING'`.
  - Disables/enables FKs, deletes all user-table data, reseeds identities, preserves schema.
  - **After cleanup, run `40_Crear_Usuario_Admin_Default.sql`** to restore login access.

## Notes
- This testing publish expects no DB password prompt script; app connects with the Windows identity of the process/user on the server.
- If reverting repo for local development, restore `appsettings.json` `Ambiente`/development connection values as needed.
- Ensure `RITRAMA2026-TESTING` exists and has required schema/security tables before running app or admin/cleanup scripts (use deploy schema scripts as appropriate).
