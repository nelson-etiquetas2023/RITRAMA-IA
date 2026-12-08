---
name: ritrama-deploy-produccion
description: Use when preparing, publishing, or adjusting a Ritrama2025 production deploy to server RITRAMASRV01 with database RITRAMA2026-PRO using SQL Server authentication and production-mode UI/configuration.
---

# Ritrama Deploy Producción (RITRAMASRV01 / RITRAMA2026-PRO)

## Overview

Reference for the **production** deployment configuration of Ritrama2025: server `RITRAMASRV01`, database `RITRAMA2026-PRO`, **SQL Server authentication** (usuario `Npino`), ambiente `Produccion`, y estilo visual verde normal de producción.

## Environment / Configuration

- **Server:** `RITRAMASRV01`
- **Database:** `RITRAMA2026-PRO`
- **Auth (app DB connection):** SQL Server (`User ID=Npino`, `Password=123`), `Integrated Security` deshabilitada.
- **Ambiente:** `Produccion`
- **Connection string (Produccion):**
  `Server=RITRAMASRV01;Initial Catalog=RITRAMA2026-PRO;User ID=Npino;Password=123;Encrypt=True;TrustServerCertificate=True;Connect Timeout=15;`

### Config files
- `appsettings.json`: set `Ambiente` to `Produccion` for a production-ready publish; set `ConnectionStrings` and `ConnectionStringsEnvironment:Produccion` to the string above.
- `appsettings.Production.json`: keep aligned with the same production connection/environment values.
- `Program.cs` production validation (`TryValidateProductionConnection` / `EsDestinoProduccionValido`) requires:
  - `DataSource = RITRAMASRV01`
  - `InitialCatalog = Ritrama2026-PRO` (case-insensitive)
  - `UserID = Npino`
  - Password no vacía
  - `IntegratedSecurity = false`

## UI behavior in Produccion
- **Main / Login:** mantienen el estilo **verde** normal de producción (no rojo). El tema rojo aplica solo a `Testing`.

## Publish (binaries to carry to server)

```powershell
dotnet publish Ritrama2025.csproj -c Release -r win-x64 --self-contained true -o .\publish\prod-RITRAMA2026-PRO
```

- Output: `publish\prod-RITRAMA2026-PRO\`
- `Scripts\Deploy\**` and root `Scripts\*.sql` are copied to output/publish per project settings.

## Startup
- Configurado para **ejecución directa** de `Ritrama2025.exe` con la conexión de producción en la configuración del publish (sin depender del prompt de contraseña en runtime).
- Alternativa existente: `Scripts/Deploy/Iniciar-Ritrama-Produccion.cmd/.ps1` puede solicitar la contraseña SQL e inyectar la conexión por variables de entorno (flujo con prompt); ajustar según preferencia operativa.

## Notes
- La contraseña SQL queda en la configuración del publish/repositorio según lo solicitado; proteger el acceso a los binarios/carpeta.
- Asumir que `RITRAMA2026-PRO` en `RITRAMASRV01` está creada y lista (esquema/datos/usuarios) salvo que se indique preparar BD.
- Si se revierte el repo para desarrollo local, restaurar `appsettings.json` `Ambiente`/conexiones de desarrollo según corresponda.
- Para testing usar el skill `ritrama-deploy-testing` (BD `RITRAMA2026-TESTING`, Integrated Security, UI roja).
