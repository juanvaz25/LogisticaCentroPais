# Guía Definitiva de Despliegue en MonsterASP.net (Hosting Gratuito .NET 8)
## Sistema Integral Logística Centro País (LCP)

Esta guía detalla paso a paso cómo desplegar la plataforma **Logística Centro País (LCP)** en el hosting gratuito **MonsterASP.net**, configurando la base de datos SQL Server en la nube, publicando el backend **LCP.Api** y el frontend **LCP.Web**, y conectando la aplicación móvil **LCP.Mobile** (Blazor Hybrid / Android).

---

## 1. Características del Hosting MonsterASP.net

MonsterASP.net ofrece un entorno gratuito ideal para presentaciones académicas y defensas de proyectos:
- **Soporte nativo de .NET 8.0** (CoreCLR, ASP.NET Core Runtime).
- **Base de datos MS SQL Server gratuita** (incluye servidor, usuario, contraseña y acceso externo desde SQL Server Management Studio o EF Core).
- **Web Deploy (One-Click Publish)** desde Visual Studio y acceso **FTP** con FileZilla.
- **Certificado SSL / HTTPS gratuito** incluido automáticamente.
- **SignalR y WebSockets habilitados** para el chat en tiempo real y el monitoreo de dársenas.

---

## 2. Registro y Creación del Sitio en MonsterASP.net

1. Ingresá en [https://www.monsterasp.net](https://www.monsterasp.net) y hacé clic en **"Sign Up"** o **"Try For Free"**.
2. Completá tu correo y contraseña para crear tu cuenta gratuita (no requiere tarjeta de crédito).
3. Una vez dentro del **Panel de Control (Control Panel)**:
   - Hacé clic en **"Create Website"** (o "Add Web App").
   - Seleccioná el nombre del subdominio gratuito (por ejemplo: `logisticalcp` o `lcp-centro`). Tu URL quedará como:
     ```
     https://logisticalcp.monsterasp.net
     ```
   - En **.NET Version**, seleccioná: **.NET 8.0**.
   - En **Pipeline Mode**, seleccioná: **Integrated**.

---

## 3. Creación y Configuración de la Base de Datos MS SQL Server

1. En el menú lateral del panel de MonsterASP, hacé clic en **"MS SQL Databases"**.
2. Hacé clic en **"Create Database"**:
   - **Database Name**: por ejemplo `lcp_db`.
   - **User**: asigná un usuario (ejemplo: `lcp_user`).
   - **Password**: ingresá una contraseña segura (ejemplo: `Lcp2026!Master`).
3. El panel te mostrará la información de conexión:
   - **Server / Host**: por ejemplo `sql.monsterasp.net` (o la IP provista).
   - **Database**: `lcp_db` (o el nombre que te asigne el hosting, a veces con prefijo).
   - **User ID**: `lcp_user`
   - **Password**: `Lcp2026!Master`

### Cadena de Conexión resultante:
```text
Server=sql.monsterasp.net;Database=nombre_bd_monster;User Id=usuario_monster;Password=tu_password;TrustServerCertificate=True;MultipleActiveResultSets=True;
```

---

## 4. Configuración del Proyecto para Producción

En el proyecto `LCP.Api`:

### Archivo `appsettings.Production.json` en `LCP.Api`:
Creá o editá el archivo `appsettings.Production.json` dentro de `LCP.Api`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "DatabaseProvider": "SqlServer",
  "ConnectionStrings": {
    "SqlServerConnection": "Server=sql.monsterasp.net;Database=nombre_bd_monster;User Id=usuario_monster;Password=tu_password;TrustServerCertificate=True;MultipleActiveResultSets=True;"
  },
  "Jwt": {
    "Key": "LCP_SuperSecret_Jwt_Key_Nodo_Logistico_Centro_Pais_2026_Santa_Rosa!",
    "Issuer": "LogisticaCentroPais",
    "Audience": "LogisticaCentroPaisClients"
  },
  "AdminSecretKey": "LCP_Deploy_Secret_2026!"
}
```

> [!NOTE]
> Gracias a `DbInitializer.EnsureSchemaAsync(db)` y `await db.Database.EnsureCreatedAsync()`, **no necesitás ejecutar scripts SQL manuales**. En el primer arranque, la aplicación creará automáticamente las 13 tablas relacionales normalizadas en 3FN y sembrará la configuración limpia (usuario Admin, las 6 dársenas y las tarifas base).

---

## 5. Publicación de la API (LCP.Api)

Hay dos métodos sencillos para publicar en MonsterASP:

### Método A: Publicación con Web Deploy (Recomendado - 1 Clic desde Visual Studio)

1. En el panel de MonsterASP, andá a tu sitio web y hacé clic en **"Web Deploy"** o **"Download Publish Profile"**. Se descargará un archivo `.publishsettings`.
2. Abrí la solución `LogisticaCentroPais.sln` en **Visual Studio**.
3. Hacé clic derecho sobre el proyecto **`LCP.Api`** -> **Publicar... (Publish)**.
4. Seleccioná **"Importar perfil" (Import Profile)** y elegí el archivo `.publishsettings` descargado.
5. En la configuración del perfil:
   - Configuración: **Release**.
   - Marco de destino: **net8.0**.
   - Modo de implementación: **Dependiente del marco (Framework-dependent)**.
6. Hacé clic en **"Publicar"**. Visual Studio compilará y subirá los archivos directamente al servidor.
7. Al finalizar, abrí `https://tu-sitio.monsterasp.net/swagger` para verificar que la API responde con éxito.

---

### Método B: Publicación Manual por FTP (FileZilla)

1. En tu terminal o consola de comandos, parate en la carpeta raíz del proyecto y ejecutá:
   ```powershell
   dotnet publish LCP.Api/LCP.Api.csproj -c Release -o ./publish/api
   ```
2. Abrí **FileZilla** (o cualquier cliente FTP) con los datos provistos por MonsterASP:
   - **Host**: `ftp.monsterasp.net`
   - **Username**: tu usuario FTP de MonsterASP
   - **Password**: tu contraseña FTP
   - **Puerto**: 21
3. Navegá a la carpeta remota `/site/wwwroot/`.
4. Subí todo el contenido de la carpeta local `./publish/api/` dentro de `/site/wwwroot/`.

---

## 6. Publicación del Frontend Web (LCP.Web)

Para el sistema web MVC (`LCP.Web`):

### Configuración de `ApiSettings` en `LCP.Web/appsettings.Production.json`:
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "ApiSettings": {
    "BaseUrl": "https://tu-api.monsterasp.net"
  }
}
```

### Opciones de Despliegue para LCP.Web:
- **Opción 1 (Sitio Separado en MonsterASP o Somee)**: Crear un segundo sitio web gratuito (ej: `lcp-web.monsterasp.net` o en `Somee.com`), publicando `LCP.Web` de la misma manera (Web Deploy o FTP) apuntando a la URL pública de la API.
- **Opción 2 (Aplicación Virtual / Subcarpeta)**: En el panel de MonsterASP -> "Virtual Directories", crear una aplicación virtual `/web` y subir `LCP.Web` allí.
- **Opción 3 (Ejecución Local de Presentación)**: Podés mantener la API y la BD en la nube en MonsterASP, y correr `LCP.Web` o `LCP.Mobile` en tu máquina conectándose a la nube (`https://tu-api.monsterasp.net`).

---

## 7. Conexión de la App Móvil (LCP.Mobile Blazor Hybrid / Android)

Para que la aplicación móvil ejecute en cualquier dispositivo Android físico o emulador contra el servidor en la nube:

1. En la app móvil, el servicio `InMemoryTokenStorage` tiene configurada la URL base de la API.
2. Al iniciar la aplicación en el emulador o teléfono Android:
   - En la pantalla de Login o Configuración, podés establecer la URL del servidor como:
     ```text
     https://tu-api.monsterasp.net
     ```
   - O bien podés editar la URL por defecto en `LCP.Mobile.Components/Services/InMemoryTokenStorage.cs`:
     ```csharp
     public InMemoryTokenStorage(string defaultBaseUrl = "https://tu-api.monsterasp.net")
     ```
3. Compilar el APK para Android:
   ```powershell
   dotnet publish LCP.Mobile/LCP.Mobile.csproj -f net8.0-android -c Release
   ```
4. El archivo `.apk` generado en `bin/Release/net8.0-android/publish/` se puede instalar directamente en cualquier teléfono o emulador de Android.

---

## 8. Primer Ingreso y Credenciales del Sistema Limpio

Una vez desplegado con la base de datos limpia, el sistema cuenta con el único usuario administrador raíz:

- **URL de Acceso**: `https://tu-sitio.monsterasp.net` (o tu Web MVC)
- **Usuario Administrador**: `admin@lcp.com`
- **Contraseña Inicial**: `Admin123!`
- **Rol**: `Administrador`

### Estado Inicial del Sistema Limpio:
1. **Dársenas**: Las 6 dársenas físicas creadas con estado **Libre** y capacidad disponible (120-150 m³ cada una).
2. **Tarifas**: Las 8 tarifas paramétricas del sistema cargadas y vigentes.
3. **Operaciones / Clientes / Choferes**: **0 registros**. El sistema está completamente limpio para cargar clientes, contratos, choferes y despachos nuevos durante la demostración al profesor.
