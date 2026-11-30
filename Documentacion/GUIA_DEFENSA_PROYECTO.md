# Guía Completa para la Defensa Académica del Proyecto
## Sistema Logística Centro País (LCP) - Nodo Logístico Santa Rosa, La Pampa

Este documento está diseñado como **manual de estudio y guion de presentación** para la defensa oral del proyecto ante la cátedra evaluadora. Contiene la justificación teórica, el mapa de cumplimiento de consignas, el recorrido paso a paso de cada funcionalidad por código, y las respuestas a las preguntas técnicas más frecuentes.

---

## 1. Cumplimiento de Consignas y Requisitos del Profesor

| Requisito de la Cátedra | Estado | Implementación en el Proyecto |
| :--- | :---: | :--- |
| **Tecnología .NET Blazor Hybrid testeada s/Android** | Cumplido | Proyecto `LCP.Mobile` (.NET 8 MAUI + Blazor Hybrid) compartiendo componentes Razor con `LCP.Mobile.Components`. |
| **Mínimo 8 tablas relacionales en 3FN** | Superado (13 tablas) | `Usuarios`, `ClientesEmpresa`, `Conductores`, `TarifasConfiguracion`, `Darsenas`, `ContratosAlquilerDarsena`, `SolicitudesOperacion`, `Viajes`, `LotesInventario`, `Liquidaciones`, `TareasCalendario`, `DocumentosAdjuntos`, `MensajesChat`. Normalizadas en Tercera Forma Normal sin redundancia transitiva. |
| **Mínimo 10 pantallas en App Móvil** | Superado (14 pantallas) | 1. Splash Intro Animada 2. Login / Autenticación 3. Menú Principal (Hub de Funciones) 4. Monitoreo de Patio y Dársenas 5. Contratos de Dársenas 6. Nueva Solicitud Logística 7. Detalle de Operación 8. Hoja de Ruta GPS del Conductor 9. Inbox de Conversaciones 10. Sala de Chat Tripartita / Incidentes 11. Liquidaciones y Facturación 12. Calendario Logístico 13. Mi Perfil y Seguridad 14. Documentos y Remitos. |
| **Login de usuarios y control de acceso** | Cumplido | Autenticación JWT en API y Cookie segura en Web. Roles RBAC: `Administrador`, `Operador`, `Auditor`, `Cliente`, `Conductor`. Sesión con caducidad por inactividad de 30 minutos. |
| **Pantalla de inicio (Acceso Central a Funciones)** | Cumplido | Dashboard responsivo con accesos directos contextuales según el rol autenticado y Dark Theme de alto contraste. |
| **Despliegue en repositorio GitHub** | Cumplido | Código estructurado en capas, versionado con `.gitignore` para .NET y listo para repositorio público o privado. |
| **Desplegar Backend y BD en Hosting Gratuito** | Cumplido | Preparado para **MonsterASP.net** / **Somee** con soporte de MS SQL Server o SQLite y Web Deploy / FTP. |
| **Seguridad de rutas en Backend (JWT)** | Cumplido | Endpoints protegidos con `[Authorize(Roles = "...")]`, Tokens Bearer firmados con clave HMAC-SHA256 y expiración controlada. Hardening de encabezados HTTP (`X-Content-Type-Options`, `X-Frame-Options`, `X-XSS-Protection`). |
| **Buenas prácticas de programación** | Cumplido | Arquitectura en capas limpia, Inyección de Dependencias, Patrón Typed HttpClient, DTOs compartidos, WebSockets reactivos con SignalR, principios SOLID. |

---

## 2. Arquitectura de Software y Patrones de Diseño

El sistema está construido siguiendo una **Arquitectura en Capas Desacoplada**:

```mermaid
flowchart TD
    subgraph Clientes ["Capa de Presentación (Frontend)"]
        Web["LCP.Web\n(ASP.NET Core MVC)"]
        Mobile["LCP.Mobile / LCP.Mobile.Web\n(Blazor Hybrid .NET MAUI / Android)"]
    end

    subgraph Shared ["Capa Transversal"]
        DTOs["LCP.Shared\n(DTOs, Enums, Constantes)"]
    end

    subgraph Backend ["Capa de Servicios & Backend"]
        API["LCP.Api\n(Controllers REST + SignalR Hubs)"]
        Services["Servicios de Dominio\n(LiquidacionService, FileStorageService, etc.)"]
        EF["Entity Framework Core 8\n(LcpDbContext - Code First)"]
    end

    subgraph Datos ["Capa de Persistencia"]
        DB[(MS SQL Server / SQLite)]
        Storage[Almacenamiento Local Seguro\n/uploads/ remitos y licencias]
    end

    Web -->|Typed HttpClient + JWT/Cookie| API
    Mobile -->|MobileApiClient + Bearer JWT| API
    Web -.-> DTOs
    Mobile -.-> DTOs
    API -.-> DTOs
    API --> Services
    Services --> EF
    EF --> DB
    Services --> Storage
    API -->|SignalR WebSockets| Web
    API -->|SignalR WebSockets| Mobile
```

### Patrones de Diseño Clave:
1. **Typed HttpClient**: `ILcpApiClient` en Web y `IMobileApiClient` en Móvil. Toda la comunicación con los datos pasa por la Web API; la capa MVC jamás toca la base de datos de manera directa.
2. **Repository & Unit of Work Implícito**: Implementado a través de EF Core (`DbContext` y `DbSet<T>`).
3. **Data Transfer Object (DTO)**: Aisla las entidades de dominio de la capa visual para prevenir ataques de *Overposting* y desacoplar los contratos de red.
4. **Publish-Subscribe (SignalR Hubs)**: `PatioHub` y `ChatIncidentesHub` transmiten eventos asíncronos vía WebSockets para que las vistas se actualicen sin recargar el navegador ni la app móvil.
5. **Separation of Concerns (SoC) / Segregación de Funciones**: Los conductores mueven la mercadería en ruta, pero únicamente el Operador de Patio confirma la descarga física y da ingreso formal al inventario.

---

## 3. Explicación Didáctica Módulo por Módulo (Para la Exposición)

### MÓDULO 1: Dársenas y Patio Logístico
- **¿Qué resuelve en el negocio?**
  Controla los 6 muelles físicos de carga, descarga y cross-docking del Centro de Transferencia en Santa Rosa, La Pampa.
- **¿Cómo está implementado en código?**
  - **Entidad**: `Darsena` (Número, Código, Capacidad en pallets y m³, EstadoActual: `Libre`, `Ocupada`, `Mantenimiento`, `Reservada`).
  - **Controlador**: `DarsenasController.cs` (`[HttpGet]`, `[HttpPut("{id}/estado")]`).
  - **Cálculo de ocupación**: `_db.LotesInventario.GroupBy(l => l.DarsenaId)` suma dinámicamente los m³ de mercadería almacenada para comparar contra la capacidad máxima.
  - **Tiempo Real**: Al cambiar el estado de una dársena, el método `ActualizarEstado` invoca `_patioHub.Clients.All.SendAsync("DarsenaActualizada", darsenaDto)`, refrescando instantáneamente los paneles en la Web y en los teléfonos móviles.

---

### MÓDULO 2: Chat Tripartito e Incidentes en Ruta
- **¿Qué resuelve en el negocio?**
  Permite la coordinación en vivo entre los tres actores indispensables de un viaje: la **Empresa Cliente**, el **Operador del Centro Logístico** y el **Conductor del Camión**.
- **¿Cómo está implementado en código?**
  - **Salas Contextuales**: Cada operación genera una sala aislada bajo el identificador `GRP-SOL-{solicitudId}`.
  - **Autorización Estricta**: `IChatAuthorizationService.PuedeAccederAConversacionAsync()` valida que ningún usuario ajeno a la operación pueda escuchar o leer mensajes.
  - **Alertas de Incidentes**: Si el chofer reporta una contingencia climática o mecánica (`EsIncidenteRuta == true`), el endpoint dispara en SignalR el evento `AlertaIncidente`, alertando visualmente al operador para reasignar turnos de dársena o avisar al cliente.
  - **Cierre Idempotente**: Al completarse la misión física, la sala se finaliza y archiva automáticamente.

---

### MÓDULO 3: Choferes y Gestión de Flota
- **¿Qué resuelve en el negocio?**
  Administra tanto los transportistas de la **Flota Oficial LCP** (camiones de la empresa) como los **Choferes Propios / Tercerizados** propuestos por las empresas clientes.
- **¿Cómo está implementado en código?**
  - **Entidad**: `Conductor` (CUIL, Patente, Capacidad en kg y m³, TipoConductor: `FlotaLCP` o `ChoferPropio`, EstadoPostulacion: `Pendiente`, `Aprobada`, `Rechazada`).
  - **Controlador**: `ConductoresController.cs`.
  - **Seguridad en Archivos**: `FileStorageService.cs` valida que los comprobantes de licencia de conducir y póliza de seguro sean únicamente extensiones seguras (`.pdf`, `.jpg`, `.png`), sanitizando nombres con GUIDs contra ataques de Path Traversal.
  - **Generación de Accesos**: Al aprobarse un chofer, el sistema genera automáticamente un `Usuario` con rol `Conductor`, contraseña provisoria cifrada (`SHA-256 + Salt`) y marca de primer cambio obligatorio de clave.

---

### MÓDULO 4: Rutas Pampeanas y Estimación Logística
- **¿Qué resuelve en el negocio?**
  Modela el nodo logístico de Santa Rosa como punto neurálgico de La Pampa, calculando distancias, consumos y tiempos estimados de arribo hacia los corredores provinciales y nacionales.
- **¿Cómo está implementado en código?**
  - **Corredores**: Santa Rosa <-> General Pico (135 km), Realicó (175 km), General Acha (105 km), Toay (12 km), Eduardo Castex (85 km), 25 de Mayo (410 km), CABA (615 km).
  - **Doble Tramo vs Tramo Simple**: En `OperacionDTOs.cs`, la propiedad computada `EsDobleViaje` detecta si es `FlotaLCP` (el camión debe viajar desde Base LCP a buscar la carga y luego regresar, o salir de LCP a entregar y retornar).
  - **Velocidad Promedio**: Se calcula a **70 km/h** promedio en camión pesado (`HorasViajeEstimadas = DistanciaTramoSimpleKm / 70.0`).
  - **Estimación Dinámica de Llegada**: `FechaHoraEstimadaLlegada = FechaSalidaCliente.AddHours(HorasViajeEstimadas)`.

---

### MÓDULO 5: Despacho, Arribo y Control Físico de Descarga
- **¿Qué resuelve en el negocio?**
  Garantiza el cumplimiento estricto del circuito de trazabilidad logística desde el pedido inicial hasta el almacenamiento en el depósito.
- **¿Cómo está implementado en código?**
  - **Paso 1: Solicitud**: El cliente solicita ingreso o retiro (`SolicitudOperacion`, estado `Pendiente`).
  - **Paso 2: Confirmación y Turno**: El Operador evalúa el cubicaje (m³) disponible en la dársena alquilada y asigna turno (`EstadoSolicitud.Programada`).
  - **Paso 3: Hoja de Ruta**: El Conductor reporta hitos (Paso 1 al 5 en Flota LCP, Paso 1 al 3 en Chofer Propio).
  - **Paso 4: Arribo al Muelle**: Al llegar a Base LCP, la dársena cambia a `Ocupada` mediante SignalR.
  - **Paso 5: Control Físico de Descarga (`CompletarDescarga`)**:
    - **Regla de Oro**: El camionero **NO** puede confirmar la descarga. Solo el **Operador de Patio** físicamente descarga los bultos, verifica el remito e ingresa el nuevo stock en la tabla `LotesInventario`.
    - Al guardarse el stock, se genera automáticamente la `Liquidacion` y se libera el muelle de la dársena (preservando el contrato del cliente).

---

### MÓDULO 6: Facturación Paramétrica y Auditoría
- **¿Qué resuelve en el negocio?**
  Calcula de manera transparente y paramétrica el costo de cada servicio logístico y previene fraudes mediante auditoría previa.
- **¿Cómo está implementado en código?**
  - **Servicio de Dominio**: `LiquidacionService.cs`.
  - **Fórmula Paramétrica**:
    $$\text{Importe} = (\text{Km} \times \text{Tarifa}_{\text{Km}}) + (\text{Kg} \times \text{Tarifa}_{\text{Kg}}) + (\text{m}^3 \times \text{Tarifa}_{\text{m}^3}) + \text{Cargo Muelle}$$
  - **Segregación de Funciones**: Toda liquidación nace obligatoriamente en `EstadoLiquidacion.PendienteDeAuditoria`.
  - **Validación Documental**: El método `AuditarLiquidacion` en `LiquidacionesController.cs` rechaza cualquier intento de confirmación si no existe previamente un archivo de factura o remito subido por el cliente o transportista.

---

### MÓDULO 7: Calendario Logístico
- **¿Qué resuelve en el negocio?**
  Permite planificar actividades operativas del centro logístico (turnos especiales, mantenimientos preventivos de dársenas, reuniones de auditoría).
- **¿Cómo está implementado en código?**
  - **Controlador**: `CalendarioController.cs`.
  - **Restricción de Rol**: Solo el `Administrador` posee permisos para crear o eliminar eventos (`[Authorize(Roles = "Administrador")]`).
  - **Compatibilidad**: Expone rangos `start`/`end` compatibles con FullCalendar y componentes Blazor.

---

## 4. Preguntas Típicas del Profesor y Cómo Responderlas

### P1: "¿Por qué utilizaron una API separada en lugar de que la aplicación MVC consulte directamente a Entity Framework?"
> **Respuesta sugerida:**
> *"Implementamos el patrón de Arquitectura Desacoplada (Backend as a Service). Al centralizar todas las reglas de negocio, la seguridad JWT y los accesos a la base de datos en `LCP.Api`, logramos que tanto el frontend Web MVC (`LCP.Web`) como la aplicación móvil Blazor Hybrid (`LCP.Mobile`) compartan exactamente el mismo backend y los mismos DTOs. Si la web accediera directamente a la base de datos, habríamos tenido que duplicar la lógica de negocio y las validaciones para la app móvil."*

### P2: "¿Cómo demuestran que la base de datos está en Tercera Forma Normal (3FN)?"
> **Respuesta sugerida:**
> *"Cumple las tres formas normales:
> 1. **1FN**: Cada campo es atómico (no hay listas concatenadas en columnas), y cada tabla tiene una Clave Primaria (Id autonumérico).
> 2. **2FN**: Cumple 1FN y todos los atributos no clave dependen funcionalmente de la totalidad de la clave primaria (no de subconjuntos de claves compuestas).
> 3. **3FN**: No existen dependencias transitivas. Por ejemplo, en `SolicitudesOperacion` se almacena `ClienteEmpresaId` y `DarsenaId` como Claves Foráneas; la razón social, CUIT o cubicaje de la dársena se consultan en sus respectivas tablas (`ClientesEmpresa` y `Darsenas`), evitando redundancias o anomalías de modificación."*

### P3: "¿Por qué el conductor no puede marcar como completada la descarga del camión?"
> **Respuesta sugerida:**
> *"Es una regla de control interno y buenas prácticas logísticas (Separación de Responsabilidades). El conductor tiene como función transportar la carga y notificar su llegada a la dársena. Pero quien da fe del estado físico de los bultos, verifica que no haya faltantes ni roturas y asume la responsabilidad del stock en depósito es el Operador de Patio. Por ello, en el código (`SolicitudesController.CompletarDescarga`), solo los roles `Operador` y `Administrador` pueden generar el lote de inventario y dar por concluida la descarga."*

### P4: "¿Cómo funciona la seguridad de los tokens JWT y las sesiones de 30 minutos?"
> **Respuesta sugerida:**
> *"Al autenticarse en `/api/auth/login`, la API genera un token JWT firmado con HMAC-SHA256 (`TokenService.cs`) que encapsula los claims del usuario (Id, Email, Rol, ClienteId) y una vigencia de 30 minutos. En la aplicación móvil, `InMemoryTokenStorage` verifica tanto la expiración del token como el tiempo de inactividad del usuario (>30 min), forzando el cierre de sesión reactivo. En la aplicación Web, se utiliza autenticación por Cookies seguras con `HttpOnly`, `SameSite=Lax` y protección CSRF mediante Tokens Antiforgery."*

### P5: "¿Cómo resolvieron la comunicación en tiempo real con SignalR?"
> **Respuesta sugerida:**
> *"Utilizamos ASP.NET Core SignalR. Para el patio logístico creamos `PatioHub`, donde cada cambio de estado de una dársena emite un broadcast a todos los clientes conectados. Para el chat e incidentes creamos `ChatIncidentesHub`, que utiliza 'Grupos' (`Groups.AddToGroupAsync`) basados en el identificador de la operación (`GRP-SOL-{id}`). Esto garantiza que los mensajes y alertas de incidentes solo viajen a las partes involucradas (cliente, chofer y operador) sin saturar a usuarios ajenos."*
