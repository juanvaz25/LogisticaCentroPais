# Sistema de Gestion y Trazabilidad Logistica - Logistica Centro Pais (LCP)

Plataforma integral de software disenada para la administracion operativa, control de patio, gestion de flotas, seguimiento de rutas y liquidacion comercial del Centro de Transferencia y Cargas ubicado en Santa Rosa, Provincia de La Pampa, Argentina.

El sistema esta construido sobre el ecosistema .NET 8, combinando una arquitectura orientada a servicios (Web API RESTful con WebSockets mediante SignalR), una interfaz de administracion web (ASP.NET Core MVC) y una aplicacion movil multiplataforma (.NET MAUI Blazor Hybrid para Android y Web).

---

## Tabla de Contenidos

1. Descripcion General del Negocio
2. Arquitectura de Software y Tecnologias
3. Estructura de Proyectos
4. Modelo de Datos Relacional (Tercera Forma Normal)
5. Matriz de Roles y Control de Acceso (RBAC)
6. Modulos Funcionales del Sistema
7. Requisitos Previos del Entorno
8. Guia de Puesta en Marcha en Desarrollo
9. Credenciales de Acceso y Estado Inicial
10. Separacion de Ambientes (Desarrollo y Produccion)
11. Despliegue en Hosting
12. Documentacion de Endpoints (Swagger UI)

---

## 1. Descripcion General del Negocio

Logistica Centro Pais (LCP) opera como nodo logistico estrategico en la interseccion de las rutas nacionales 5 y 35, articulando el flujo de cargas entre el centro y sur de la Republica Argentina.

El sistema digitaliza el ciclo completo de la cadena de suministro en el predio:
- Arrendamiento temporal de darsenas de carga y descarga (cross-docking y acopio).
- Planificacion y gestion de turnos para recepcion y expedicion de mercaderias.
- Trazabilidad de viajes sobre corredores provinciales y nacionales con calculo de tiempos y distancias.
- Coordinacion tripartita en tiempo real entre la Empresa Cliente, el Operador Logistico y el Chofer.
- Notificacion temprana de incidentes mecanicos, demoras viales o contingencias climaticas en ruta.
- Control fisico estricto de mercaderia en muelle, ingreso formal a stock y deduccion por despacho.
- Calculo parametrico transparente de liquidaciones y facturacion bajo supervision de auditoria contable.

---

## 2. Arquitectura de Software y Tecnologias

El proyecto adopta una Arquitectura en Capas Desacoplada que asegura la separacion de responsabilidades, la alta cohesión y el bajo acoplamiento:

```
[ Capa de Presentacion ]
  ├── LCP.Web (ASP.NET Core 8 MVC) -> Puerto 5147
  └── LCP.Mobile / LCP.Mobile.Web (.NET MAUI Blazor Hybrid) -> Puerto 5062 / Android

[ Capa Transversal ]
  └── LCP.Shared (Modelos DTO, Enums de Negocio, Constantes del Sistema)

[ Capa de Backend & Servicios ]
  ├── LCP.Api (ASP.NET Core 8 Web API + SignalR Hubs) -> Puerto 5152
  └── Servicios de Dominio (LiquidacionService, FileStorageService, ChatAuthorization)

[ Capa de Persistencia ]
  ├── Entity Framework Core 8 (Code First)
  ├── Base de Datos Relacional: MS SQL Server o SQLite
  └── Almacenamiento Local Seguro: wwwroot/uploads/ con sanitizacion GUID
```

### Tecnologias y Patrones de Diseno:
- Framework Base: .NET 8.0 LTS (C# 12).
- API RESTful: ASP.NET Core Web API con documentacion OpenAPI/Swagger.
- Comunicacion en Tiempo Real: ASP.NET Core SignalR sobre WebSockets (PatioHub y ChatIncidentesHub).
- Cliente HTTP Tipado: Patron Typed HttpClient (`ILcpApiClient` e `IMobileApiClient`) para desacoplar el frontend de la base de datos.
- Seguridad y Autenticacion: JSON Web Tokens (JWT) con algoritmo HMAC-SHA256 en API y Cookies seguras con proteccion Antiforgery (CSRF) en Web.
- Persistencia: Entity Framework Core 8 con soporte multi-proveedor (SQL Server y SQLite).
- Interfaz Movil: Blazor Hybrid alojado en WebView nativo de .NET MAUI para ejecucion en Android y modo emulacion Web (`LCP.Mobile.Web`).

---

## 3. Estructura de Proyectos

La solucion `LogisticaCentroPais.sln` contiene los siguientes proyectos:

| Proyecto | Tipo de Proyecto | Descripcion y Responsabilidad |
| :--- | :--- | :--- |
| `LCP.Api` | Web API RESTful | Servidor central. Expone controladores REST, gestiona la persistencia EF Core, maneja autenticacion JWT y difunde eventos por SignalR. |
| `LCP.Web` | ASP.NET Core MVC | Portal web administrativo. Consume `LCP.Api` mediante cliente HTTP tipado. Incluye tableros, administracion de flota, patio y contratos. |
| `LCP.Mobile` | .NET MAUI Blazor Hybrid | Aplicacion movil para dispositivos fisicos y emuladores Android. |
| `LCP.Mobile.Components` | Razor Class Library (RCL) | Componentes de interfaz de usuario Blazor y servicios compartidos entre la app nativa MAUI y la version web movil. |
| `LCP.Mobile.Web` | ASP.NET Core Web App | Servidor local para ejecutar y depurar la interfaz movil en un navegador web sin necesidad de emulador Android. |
| `LCP.Shared` | Biblioteca de Clases | Entidades comunes, contratos de transferencia (DTOs), enumeraciones y constantes compartidas por todas las capas. |

---

## 4. Modelo de Datos Relacional (Tercera Forma Normal)

La base de datos relacional esta normalizada en Tercera Forma Normal (3FN), garantizando atomicidad de datos, ausencia de redundancia funcional transitiva e integridad referencial estricta:

1. `Usuarios`: Cuentas de acceso, credenciales cifradas (SHA-256 con salt), datos de contacto y rol asignado.
2. `ClientesEmpresa`: Empresas titulares que operan en el centro logistico (Razon Social, CUIT, direccion, estado de alta).
3. `Conductores`: Registro de choferes (Flota LCP oficial o Chofer Propio del cliente, CUIL, patente de camion, capacidad en kg y m3).
4. `TarifasConfiguracion`: Valores parametricos vigentes del sistema (costo por km, kg, m3, estadia y alquiler de darsena).
5. `Darsenas`: Las 6 bahias fisicas de muelle (capacidad en pallets y m3, estado operativo actual).
6. `ContratosAlquilerDarsena`: Acuerdos de arrendamiento de darsenas por cliente (Planes: Trimestral, Semestral, Anual).
7. `SolicitudesOperacion`: Ordenes logisticas de ingreso o egreso de mercaderia (origen, destino, cubicaje, turno programado).
8. `Viajes`: Trazabilidad operativa del transporte (estado de viaje, hitos GPS, puerta asignada, observaciones).
9. `LotesInventario`: Mercaderia fisica almacenada en darsena con stock disponible (unidades, bultos, peso, cubicaje).
10. `Liquidaciones`: Comprobantes contables emitidos tras la prestacion de servicios logisticos o canones de alquiler.
11. `TareasCalendario`: Planificacion de turnos, mantenimientos de muelle y reuniones operativas.
12. `DocumentosAdjuntos`: Registro de remitos, facturas comerciales, licencias de conducir y polizas de seguro cargadas.
13. `MensajesChat`: Mensajeria contextual por sala de viaje e incidentes reportados en ruta.

---

## 5. Matriz de Roles y Control de Acceso (RBAC)

El acceso al sistema esta regulado por un esquema de autorizacion basado en roles (Role-Based Access Control):

| Funcionalidad / Modulo | Administrador | Operador de Patio | Auditor Contable | Empresa Cliente | Conductor |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Monitoreo de Darsenas en Vivo | Total | Total | Lectura | Lectura | No |
| Cambio de Estado de Darsena | Si | Si | No | No | No |
| Solicitud de Alquiler de Darsena | Si | No | No | Si | No |
| Aprobacion Tecnica de Alquiler | Si | No | Si | No | No |
| Creacion de Solicitudes Logisticas | Si | No | No | Si | No |
| Programacion y Confirmacion de Turnos | Si | Si | No | No | No |
| Hoja de Ruta y Reporte de Hitos GPS | No | No | No | No | Si |
| Control Fisico y Descarga de Stock | Si | Si | No | No | No |
| Validacion y Aprobacion de Liquidaciones | Si | No | Si | No | No |
| Chat Tripartito de Operacion | Total | Asignadas | No | Propias | Asignadas |
| Reporte de Incidente en Ruta | No | No | No | No | Si |
| Gestion de Agenda y Calendario | Total | Lectura | Lectura | No | No |
| Alta y Aprobacion de Choferes | Si | No | Si | Postulacion | No |

---

## 6. Modulos Funcionales del Sistema

### 6.1. Darsenas y Control de Patio
- Visualizacion en tiempo real de los 6 muelles del centro de transferencia.
- Estados operativos: Libre, Ocupada, En Mantenimiento, Reservada.
- Calculo dinámico de ocupacion volumetrica sumando los lotes de inventario alojados en cada darsena.
- Transmision reactiva de eventos via SignalR (`PatioHub`): toda actualizacion impacta al instante en las pantallas conectadas sin necesidad de refrescar la pagina.

### 6.2. Rutas Pampeanas y Corredores Logisticos
- Centro pivotante en Santa Rosa, La Pampa, con calculo de distancias hacia los principales nodos:
  - Santa Rosa <-> General Pico: 135 km
  - Santa Rosa <-> Realico: 175 km
  - Santa Rosa <-> General Acha: 105 km
  - Santa Rosa <-> Toay: 12 km
  - Santa Rosa <-> Eduardo Castex: 85 km
  - Santa Rosa <-> 25 de Mayo: 410 km
  - Santa Rosa <-> Ciudad Autonoma de Buenos Aires (CABA): 615 km
- Estimacion automatica de duracion de viaje a 70 km/h promedio en camiones pesados.
- Diferenciacion de modalidad:
  - Flota LCP: Doble viaje (tramo de ida a buscar carga + tramo de retorno a base).
  - Chofer Propio: Tramo simple directo hacia el muelle.

### 6.3. Circuito de Despacho, Arribo y Control Fisico
Segregacion de funciones y control interno estricto:
1. El cliente genera la solicitud de ingreso o retiro indicando darsena y cubicaje.
2. El operador confirma el turno validando que el volumen solicitado no exceda la capacidad maxima de la darsena.
3. El camionero realiza el viaje y registra los hitos en su hoja de ruta.
4. Al llegar al predio, el camionero reporta su posicionamiento en muelle (la darsena pasa a estado Ocupada).
5. Exclusivamente el Operador de Patio realiza la descarga fisica, coteja el remito e ingresa formalmente la mercaderia a la tabla `LotesInventario` mediante el endpoint `CompletarDescarga`.
6. La solicitud se completa, se emite la liquidacion automatica y la darsena se libera preservando el contrato activo del cliente.

### 6.4. Chat Tripartito y Alerta Temprana de Incidentes
- Salas contextuales creadas por codigo de operacion (`GRP-SOL-{id}`) donde interactuan exclusivamente el Cliente, el Operador y el Chofer involucrados.
- Alertas inmediatas de incidentes viales o retrasos: el chofer marca la casilla de incidente y el mensaje emite un evento prioritario `AlertaIncidente` por SignalR para reasignacion de turnos en muelle.
- Cierre y archivado automatico de la sala una vez finalizada la mision logistica.

### 6.5. Facturacion Parametrica y Auditoria
- Liquidacion automatica de alquileres de darsena segun tarifas vigentes.
- Liquidacion automatica de viajes de transporte:
  - Flota LCP: `(Km * TarifaKm) + (Kg * TarifaKg) + (m3 * TarifaM3) + Cargo Muelle`.
  - Chofer Propio: Unicamente cargo operativo de muelle y estadia.
- Segregacion de funciones contable: Toda liquidacion se crea en estado `PendienteDeAuditoria`. El Auditor o Administrador solo puede aprobarla tras verificar la existencia de un comprobante de factura o remito respaldatorio adjunto.

---

## 7. Requisitos Previos del Entorno

Para compilar y ejecutar la solucion localmente se requiere:
- .NET 8.0 SDK (version 8.0.100 o superior).
- Visual Studio 2022 (version 17.8 o superior) con las cargas de trabajo:
  - Desarrollo de ASP.NET y web.
  - Desarrollo con .NET Multi-platform App UI (.NET MAUI).
- O alternativamente Visual Studio Code con el C# Dev Kit.
- Base de datos:
  - Opcion A: MS SQL Server LocalDB (incluido con Visual Studio).
  - Opcion B: SQLite (incorporado sin instalacion adicional).

---

## 8. Guia de Puesta en Marcha en Desarrollo

### Paso 1: Clonar el Repositorio
```powershell
git clone https://github.com/juanvaz25/LogisticaCentroPais.git
cd LogisticaCentroPais
```

### Paso 2: Restaurar Dependencias y Compilar
```powershell
dotnet restore
dotnet build LogisticaCentroPais.sln
```

### Paso 3: Ejecutar la API Backend (LCP.Api)
Abra una consola y ejecute:
```powershell
dotnet run --project LCP.Api --launch-profile http
```
- La API iniciara en: `http://localhost:5152`
- Swagger UI disponible en: `http://localhost:5152/swagger`
- En el primer inicio, EF Core creara automaticamente las tablas relacionales y cargara la configuracion limpia inicial.

### Paso 4: Ejecutar el Portal Web (LCP.Web)
Abra una segunda consola y ejecute:
```powershell
dotnet run --project LCP.Web --launch-profile http
```
- El portal web administrativo iniciara en: `http://localhost:5147`

### Paso 5: Ejecutar la Version Movil
Tiene dos alternativas para ejecutar la aplicacion movil:

#### Alternativa A: Ejecucion Web Movil (Rapida para pruebas en navegador)
```powershell
dotnet run --project LCP.Mobile.Web --launch-profile http
```
- La interfaz movil se abrira en: `http://localhost:5062`

#### Alternativa B: Ejecucion en Dispositivo o Emulador Android
Desde Visual Studio:
1. Establezca `LCP.Mobile` como proyecto de inicio.
2. Seleccione el emulador Android o su dispositivo fisico conectado por USB.
3. Presione F5 para compilar y desplegar el paquete APK.

---

## 9. Credenciales de Acceso y Estado Inicial

Al inicializar la base de datos de manera limpia, el sistema cuenta con un unico usuario administrador configurado:

- URL de Acceso Web: `http://localhost:5147`
- Correo Electronico: `admin@lcp.com`
- Contrasena: `Admin123!`
- Rol: `Administrador`

### Estado Inicial del Sistema:
- Darsenas: 6 darsenas fisicas creadas y disponibles en estado Libre (capacidad de 110 a 150 m3).
- Tarifas: 8 conceptos tarifarios base vigentes (alquileres, transporte por km/kg/m3 y muelle).
- Tablas Operativas: Completamente limpias (0 operaciones, 0 choferes, 0 clientes y 0 liquidaciones de prueba).

Desde el panel de Administrador se pueden registrar los nuevos clientes, contratos y choferes para iniciar las pruebas operativas.

---

## 10. Separacion de Ambientes (Desarrollo y Produccion)

El proyecto cuenta con separacion estricta de configuracion para evitar que las pruebas de desarrollo afecten al entorno productivo:

### Desarrollo Local (`Development`):
- Archivo: `LCP.Api/appsettings.Development.json` y `LCP.Web/appsettings.Development.json`.
- Base de datos local (LocalDB o SQLite en disco).
- URLs locales (`http://localhost:5152` y `http://localhost:5147`).
- Rama de trabajo recomendada en Git: `develop`.

### Produccion (`Production`):
- Archivo: `LCP.Api/appsettings.Production.json` y `LCP.Web/appsettings.Production.json`.
- Base de datos en la nube (MS SQL Server provisto por el hosting).
- URLs publicas bajo HTTPS con certificados SSL.
- Rama de trabajo en Git: `main`.

---

## 11. Despliegue en Hosting

El sistema esta preparado para desplegarse en plataformas de hosting gratuito ASP.NET Core como MonsterASP.net o Somee:

1. Crear la base de datos MS SQL Server en el panel del hosting y obtener la cadena de conexion.
2. Configurar la cadena en `LCP.Api/appsettings.Production.json`.
3. Publicar el proyecto `LCP.Api` mediante Web Deploy desde Visual Studio o exportando por consola:
   ```powershell
   dotnet publish LCP.Api/LCP.Api.csproj -c Release -o ./publish/api
   ```
4. Subir los archivos generados al directorio `wwwroot` del hosting via FTP o Web Deploy.
5. Configurar en `LCP.Web` y en la aplicacion movil la URL publica asignada a la API.

---

## 12. Documentacion de Endpoints (Swagger UI)

Con la API en ejecucion, acceda a `http://localhost:5152/swagger` para consultar y probar interactivamente los endpoints agrupados por controlador:

- `/api/Auth`: Inicio de sesion, cambio de contrasena y renovacion de tokens.
- `/api/Darsenas`: Consulta y actualizacion del estado operativo de muelles.
- `/api/Contratos`: Arrendamiento de darsenas, revision y aprobacion de contratos.
- `/api/Solicitudes`: Creacion, confirmacion de turnos, control fisico y completitud de descargas.
- `/api/Conductores`: Postulacion, habilitacion y gestion de flota LCP y choferes propios.
- `/api/Chat`: Inbox de conversaciones, envio de mensajes y reporte de incidentes viales.
- `/api/Liquidaciones`: Emision automatica, KPIs financieros y auditoria contable.
- `/api/Calendario`: Programacion de turnos y actividades del centro de transferencia.
- `/hubs/patio`: Endpoint SignalR para sincronizacion reactiva del patio logistico.
- `/hubs/chat`: Endpoint SignalR para mensajeria y alertas en tiempo real.
