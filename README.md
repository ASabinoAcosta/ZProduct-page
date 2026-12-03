# ZProduct — Sistema POS web

Sistema de punto de venta para tienda minorista. Tecnologías: .NET 10, ASP.NET Core, Blazor Web App (Interactive Server), Entity Framework Core y PostgreSQL 18.

> **Estado:** Hitos 0–1 y Bloques 1–4 verificados localmente por la usuaria. Bloque 5 (reportes) implementado en código y pendiente de verificación local. Consulta `ESTADO_PROYECTO.md`.

## 1. Requisitos

- **.NET 10 SDK** (`dotnet --list-sdks` debe mostrar 10.0.x).
- **Visual Studio 2026** (o Visual Studio 2022 17.14 o posterior) con la carga de trabajo *Desarrollo de ASP.NET y web*.
- **PostgreSQL 18** con la base `zpage` creada a partir de `database/zpage.sql`.

## 2. Abrir la solución

1. Abre `ZProduct.sln` con Visual Studio.
2. Restaura los paquetes NuGet si Visual Studio no lo hace automáticamente.
3. Establece `ZProduct.Web` como proyecto de inicio.

## 3. Configurar la conexión a PostgreSQL

La cadena de conexión no se guarda en el repositorio. Se configura con User Secrets, desde la carpeta que contiene `ZProduct.sln`:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=zpage;Username=postgres;Password=TU_CONTRASEÑA" --project src/ZProduct.Web
```

Sustituye `TU_CONTRASEÑA` por la contraseña local de PostgreSQL. No compartas la salida de `dotnet user-secrets list`, porque muestra el valor completo.

El proyecto web utiliza el identificador de User Secrets `5389a045-6d10-4be0-a1f1-a6845087bdfd`. Las pruebas de integración comparten ese identificador.

## 4. Primer inicio y autenticación

1. Ejecuta la aplicación.
2. Si `pos.usuarios` está vacía, la aplicación redirige a `/setup` para crear el primer administrador.
3. Registra nombre, usuario y una contraseña propia de al menos 8 caracteres. El correo es opcional.
4. El primer administrador se crea usando el rol `Administrador` ya existente en `pos.roles`; después de crearlo, el registro inicial queda bloqueado en el servidor.
5. La aplicación inicia sesión automáticamente y abre el dashboard.

La contraseña se procesa con `PasswordHasher<Usuario>` de ASP.NET Core. La aplicación no crea contraseñas predeterminadas. El login, el registro inicial y el cierre de sesión se envían por formularios POST con validación antifalsificación; las cookies son HttpOnly.

El acceso al dashboard requiere autenticación. Los permisos se basan en los roles de `pos.roles` (`Administrador` y `Cajero`). Los módulos aún no implementados aparecen deshabilitados, no simulados.

## 5. Catálogo y administración de usuarios (Bloque 2)

La ruta `/productos` está disponible para usuarios autenticados: Administrador puede gestionar el catálogo y Cajero puede consultar productos activos. Las rutas `/categorias` y `/usuarios` están restringidas al rol Administrador. El catálogo permite buscar, crear, editar y desactivar/reactivar productos y categorías. La administración de usuarios permite crear, editar, cambiar contraseñas, activar y desactivar cuentas.

Reglas importantes:

- La existencia del producto se consulta, pero no se cambia desde su ficha. Las existencias deben actualizarse mediante movimientos de inventario.
- No se puede desactivar una categoría que tenga productos activos.
- No se permite asignar un producto nuevo a una categoría inactiva ni reactivar un producto cuya categoría esté inactiva.
- No se puede desactivar la propia cuenta ni quitar el rol de Administrador al último administrador activo.
- Las contraseñas se almacenan mediante `PasswordHasher<Usuario>`.
- Los roles se leen de `pos.roles`.

La usuaria confirmó que el Bloque 2 compila, pasa las pruebas y funciona en las pantallas de catálogo y usuarios.

## 6. Ventas e inventario (Bloque 3)

- `/ventas`: venta al contado para Administrador y Cajero, carrito, cálculo desde el precio del catálogo, métodos de pago, efectivo recibido y cambio, historial reciente y comprobante imprimible.
- `/inventario`: entradas, salidas y ajustes exclusivos del Administrador; consulta de existencias, stock bajo mínimo y kardex.
- Una venta guarda encabezado, detalle, pago, salidas de inventario y auditoría en una sola transacción.
- Cada cambio de existencia se registra en `pos.movimientos_inventario`; no se modifica el stock directamente desde la ficha de producto.
- No se permite inventario negativo.

El Bloque 3 fue compilado y probado localmente por la usuaria, sin errores.

## 7. Clientes, proveedores y crédito (Bloque 4)

- `/clientes`: CRUD de clientes, límite de crédito opcional y saldo pendiente (Administrador).
- `/proveedores`: CRUD de datos de contacto de proveedores (Administrador); no registra compras ni recepciones.
- `/ventas`: también permite ventas a crédito, asociadas obligatoriamente a un cliente activo.
- `/cuentas-por-cobrar`: consulta de saldos e historial de abonos; permite registrar pagos parciales o totales. Administrador consulta todas las cuentas y puede abonar cualquiera pendiente; Cajero consulta y cobra únicamente las originadas por sus propias ventas.
- En la venta a crédito se muestra la deuda pendiente total del cliente para validar su límite. Por eso el importe agregado puede incluir cuentas que un Cajero no ve en el módulo: ese usuario solo consulta las cuentas de sus propias ventas. La vista global corresponde al Administrador.
- La venta a crédito, el detalle, las salidas de inventario, la cuenta por cobrar y la auditoría se guardan en una sola transacción.
- `limite_credito = NULL` significa sin límite configurado. Cuando existe límite, el servidor lo aplica teniendo en cuenta la deuda pendiente más la nueva venta.
- La fecha de vencimiento es opcional. No se aplican plazos predeterminados, intereses ni bloqueos automáticos por mora.
- Un abono no puede superar el saldo; al saldarse la cuenta, su estado pasa a `PAGADA`.

El Bloque 4 y sus ajustes de cobranza/navegación fueron compilados y probados localmente por la usuaria. El SQL no se modificó.

## 8. Reportes (Bloque 5)

La página `/reportes` está reservada al Administrador y consulta datos reales de PostgreSQL:

- **Ventas:** período, usuario vendedor, producto y modalidad; número de ventas completadas, importe, ticket promedio, número de líneas y desglose de cantidades e importes por producto. Las anuladas no se suman a los importes.
- **Inventario:** existencias actuales, productos bajo mínimo y movimientos de inventario dentro de un período. No se suman existencias de productos distintos porque todavía no hay catálogo de unidades homogéneas (unidad, libra, litro, etc.).
- **Cuentas por cobrar:** saldo pendiente, clientes con deuda, abonos activos, antigüedad de cuentas y días vencidos cuando existe fecha de vencimiento.
- **Productos:** SKU, categoría, costo, precio, existencia, stock mínimo y estado.
- **Impresión:** vista preparada para imprimir o usar «Guardar como PDF» desde el navegador. No genera un PDF en servidor ni un comprobante fiscal.

Los filtros de fecha interpretan el día comercial en la zona `America/Santo_Domingo`. Para esta versión MVP, la tabla de productos vendidos muestra el Top 100; movimientos hasta 500; y las tablas de inventario, catálogo y detalle de cuentas hasta 1,000 filas. Los indicadores y consolidados no dependen de esos límites visuales. El servicio vuelve a comprobar el rol de Administrador en el servidor.

**Estado del Bloque 5:** implementado en código; pendiente de restore, build, tests e inspección manual en el equipo local. No se afirma compilación hasta recibir esa verificación.

Siguen pendientes decisiones de impuestos (DP-01), descuentos (DP-02), anulaciones/devoluciones y reembolsos (DP-04), turnos de caja (DP-05), formato final del comprobante (DP-06), identificación por código de barras (DP-07), política de unidades/fracciones (DP-08), compras/recepciones desde proveedores (DP-09) y despliegue (DP-10). Un producto con `impuesto_id` asignado queda bloqueado para vender hasta definir cómo aplicar el impuesto.

## 9. Ejecutar

**Desde Visual Studio:** pulsa F5 con el perfil `https`. La aplicación usa `https://localhost:7080`.

**Desde la terminal:**

```powershell
dotnet restore ZProduct.sln
dotnet build ZProduct.sln
dotnet run --project src/ZProduct.Web --launch-profile https
```

## 10. Pruebas

```powershell
dotnet test ZProduct.sln
```

Las pruebas de integración requieren PostgreSQL activo, la base `zpage` y User Secrets configurados. Para ejecutarlas por separado:

```powershell
dotnet test tests/ZProduct.IntegrationTests
```

Después de compilar y ejecutar las pruebas, prueba manualmente:

- Login, logout y acceso según rol.
- Consulta de productos como Cajero; el costo no debe mostrarse.
- Alta, edición, búsqueda y desactivación/reactivación de productos y categorías como Administrador.
- Rechazo de SKU y nombres de categoría duplicados.
- Bloqueo de desactivación de categorías que tengan productos activos.
- Confirmación de que el catálogo no permite modificar la existencia.
- Alta, edición y desactivación/reactivación de usuarios.
- Confirmación de que no se puede desactivar la propia cuenta ni degradar/desactivar al último Administrador.
- Confirmación de que una nueva solicitud con cookie de un usuario inactivo es rechazada.
- Entrada, salida y ajuste de inventario con existencia y kardex coherentes.
- Venta al contado en efectivo con cálculo de cambio, y pagos con otros métodos.
- Confirmación de que encabezado, detalle, pago, movimientos y auditoría se guardan en una sola transacción.
- Confirmación de que el Cajero ve solo sus ventas y no accede a inventario.
- Alta, edición y desactivación/reactivación de clientes y proveedores como Administrador.
- Venta a crédito con cliente activo, cuenta por cobrar creada y saldo correcto.
- Rechazo de crédito cuando se excede el límite configurado.
- Abonos parciales y totales; rechazo de abonos mayores al saldo y estado `PAGADA` al llegar a cero.
- Confirmación de que el Cajero solo ve/cobra las cuentas originadas por sus propias ventas.

### Pruebas manuales del Bloque 5

- Abrir `/reportes` como Administrador; comprobar que carga y que los cuatro reportes funcionan.
- Probar períodos con y sin ventas, y validar las fechas inclusivas.
- Filtrar ventas por vendedor, producto y modalidad; comprobar que las anuladas no se contabilizan.
- Comparar las existencias y movimientos con `/inventario`.
- Comparar saldos y abonos con `/cuentas-por-cobrar`.
- Comparar SKU, categoría, costo, precio y existencia con `/productos`.
- Imprimir el reporte y comprobar que no se impriman el sidebar, filtros ni botones.
- En inventario y productos, verificar que los indicadores se calculen sobre todos los resultados filtrados aunque la tabla tenga un límite visual.
- En cuentas por cobrar, verificar que los totales y el consolidado por cliente incluyan todas las cuentas filtradas aunque el detalle visual se limite a 1,000.
- Intentar abrir `/reportes` con un Cajero; el acceso debe rechazarse.

## 11. Arquitectura y dependencias

```text
ZProduct.Web ───────────────► ZProduct.Application ───► ZProduct.Domain
      │                                  ▲
      └──► ZProduct.Infrastructure ──────┘

ZProduct.UnitTests ─────────► ZProduct.Application, ZProduct.Domain
ZProduct.IntegrationTests ──► ZProduct.Infrastructure, ZProduct.Domain
```

`Domain` no conoce EF Core ni ASP.NET Core. `Application` define contratos. `Infrastructure` implementa persistencia, autenticación y consultas. `Web` configura cookies, endpoints HTTP y componentes Blazor.

## 12. Estructura principal

```text
ZProduct/
├── ZProduct.sln
├── ESTADO_PROYECTO.md
├── database/zpage.sql
├── docs/
├── src/
│   ├── ZProduct.Domain/
│   │   ├── Catalogo/
│   │   ├── Ventas/
│   │   ├── Inventario/
│   │   ├── Comercial/
│   │   ├── CuentasPorCobrar/
│   │   ├── Auditoria/
│   │   └── Seguridad/
│   ├── ZProduct.Application/
│   │   ├── Catalogo/
│   │   ├── Comercial/
│   │   ├── CuentasPorCobrar/
│   │   ├── Dashboard/
│   │   ├── Operaciones/
│   │   ├── Reportes/
│   │   ├── Seguridad/
│   │   └── Usuarios/
│   ├── ZProduct.Infrastructure/
│   │   ├── Catalogo/
│   │   ├── Comercial/
│   │   ├── CuentasPorCobrar/
│   │   ├── Dashboard/
│   │   ├── Operaciones/
│   │   ├── Reportes/
│   │   ├── Seguridad/
│   │   ├── Usuarios/
│   │   └── Persistencia/
│   └── ZProduct.Web/
│       ├── Components/
│       ├── Seguridad/
│       └── wwwroot/
└── tests/
    ├── ZProduct.UnitTests/
    └── ZProduct.IntegrationTests/
```

## 13. Base de datos y decisiones que se mantienen

- `database/zpage.sql` es la fuente de verdad y no se modifica desde la aplicación.
- No se utilizan migraciones de EF Core ni `EnsureCreated`.
- El esquema PostgreSQL es `pos` y contiene las 16 tablas originales.
- Los roles iniciales `Administrador` y `Cajero` ya están sembrados en `pos.roles`.
- No se incorpora ASP.NET Core Identity con su esquema predeterminado.
- `FuenteSara-Regular.otf` es una fuente original creada por la usuaria y se incluye en `wwwroot/fonts/`. Perpetua no venía incluida en el ZIP; se utiliza una pila serif de respaldo en CSS.
- El comentario de `password_hash` en el SQL menciona Argon2id/bcrypt, mientras que la implementación aprobada utiliza `PasswordHasher<TUser>` (PBKDF2). El SQL permanece intacto; esta diferencia documental debe tenerse presente.
