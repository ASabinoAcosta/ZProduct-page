# ESTADO_PROYECTO.md — ZProduct (POS)

Registro de continuidad del proyecto. Mantener los estados separados: el código escrito en este entorno no se considera compilado hasta que se ejecute en el entorno .NET del proyecto.

## 1. Resumen

- **Objetivo:** MVP web POS para un colmado familiar en República Dominicana.
- **Tecnologías:** .NET 10, C#, Blazor Web App (Interactive Server), EF Core 10, Npgsql 10.0.3 y PostgreSQL 18.6.
- **Arquitectura:** `Domain`, `Application`, `Infrastructure`, `Web`; pruebas en `tests/`.
- **Base de datos:** `zpage`, esquema `pos`, 16 tablas definidas por `database/zpage.sql`.
- **Regla crítica:** `database/zpage.sql` es la fuente de verdad. No modificarlo, no generar migraciones y no ejecutar `EnsureCreated`.
- **Secretos:** cadena `ConnectionStrings:DefaultConnection` en User Secrets. No incluir credenciales en código ni ZIP.

## 2. Estado de hitos

| Hito | Alcance | Estado actual |
|---|---|---|
| 0 | Solución inicial, proyectos, Blazor y documentación | **Terminado y probado por la usuaria.** Resultado reportado en su momento: 3 pruebas aprobadas, 0 fallidas y 1 omitida. |
| 1 | Npgsql, DbContext, entidades, mapeos y pruebas de integración | **Terminado y aprobado por la usuaria.** La usuaria confirmó expresamente que finalmente todo funciona. No se dispone aquí de conteos finales exactos; no inventarlos. |
| 2 / Bloque 1 | Login, bootstrap de administrador, cookies, autorización, layout y dashboard | **Terminado y probado por la usuaria.** Compilación, pruebas y recorrido manual confirmados por la usuaria. |
| 3 / Bloque 2 | CRUD de productos, categorías y usuarios | **Terminado y probado por la usuaria.** La usuaria confirmó que la compilación, las pruebas y el recorrido funcional fueron correctos. |
| 4 / Bloque 3 | Ventas al contado e inventario | **Terminado y aprobado por la usuaria.** La entrega corregida compiló, pasó las pruebas y funcionó en su equipo sin errores. |
| 5 / Bloque 4 | Clientes, proveedores, ventas a crédito, cuentas por cobrar y abonos | **Código implementado y revisado estáticamente; pendiente de restore, build, tests y pruebas manuales locales.** |
| 6 | Siguiente bloque | Anulaciones, reportes y exportación | Pendiente. La política de devoluciones/anulaciones y el formato de comprobante requieren validación. |
| 7 | Verificación final, documentación y empaquetado | Pendiente. |

## 3. Base técnica existente (Hitos 0 y 1)

- Solución con seis proyectos: Domain, Application, Infrastructure, Web, UnitTests e IntegrationTests.
- Hito 1 mapeó inicialmente `roles`, `usuarios`, `categorias` y `productos`. En Bloque 3 se añadieron mapeos para `ventas`, `detalle_ventas`, `pagos_venta`, `movimientos_inventario` y `auditoria`. En Bloque 4 se añadieron `clientes`, `proveedores`, `cuentas_por_cobrar` y `abonos`.
- Se utiliza `IDbContextFactory<PosDbContext>` para crear contextos por operación.
- Mapeos explícitos `HasColumnName` para respetar snake_case SQL.
- Roles sembrados en SQL: `Administrador` y `Cajero`.
- User Secrets configurado previamente por la usuaria en Web e IntegrationTests.
- La usuaria verificó localmente que Hito 1 funciona tras corregir NU1605, errores CS1061 y mapeos de columnas.

## 4. Bloque 1 implementado en código en esta entrega

### 4.1 Aplicación e infraestructura

- Contratos en `Application/Seguridad/IAutenticacionService.cs` y `Application/Dashboard/IDashboardService.cs`.
- Servicio de autenticación en `Infrastructure/Seguridad/AutenticacionService.cs`.
- Servicio de métricas en `Infrastructure/Dashboard/DashboardService.cs`.
- `PasswordHasher<Usuario>` registrado desde Infrastructure.
- El login comprueba usuario, contraseña, estado activo y rol; actualiza `ultimo_acceso`.
- El bootstrap crea un administrador únicamente si `pos.usuarios` está vacía. Consulta el rol `Administrador` por nombre; no presupone IDs.
- El bootstrap abre una transacción y bloquea `pos.usuarios` para impedir dos altas iniciales simultáneas.
- `Usuario` incorpora métodos de dominio para actualizar el hash y registrar el último acceso.

### 4.2 Web

- Autenticación por cookies HttpOnly, autorización y estado de autenticación en cascada.
- Endpoints POST para login, bootstrap y logout en `Web/Seguridad/AuthEndpoints.cs`.
- Validación antifalsificación explícita en los endpoints POST.
- Páginas `/login`, `/setup` y `/access-denied`.
- `/` protegido mediante `[Authorize]` y autorización por roles preparada para las siguientes páginas.
- Layout con sidebar marfil, contenido oscuro, identidad del usuario y logout.
- Navegación futura deshabilitada; no se han creado módulos simulados.
- Dashboard con conteos consultados de PostgreSQL: productos activos, categorías registradas y usuarios activos.

### 4.3 Identidad visual

- Login basado en `login_preview_html_primerborron/index.html`: fondo con textura, logo blanco, tarjeta marfil, campos con foco taupe y botón negro.
- Paleta de `eldiseñobase.md`: negro `#171717`, carbón `#292725`, marfil `#F5F1E9`, taupe `#B6A18D`.
- Sidebar claro y contenido oscuro, siguiendo `Document_diseño_oficial_borron.png` e `ideasugerencia_base.png`.
- Se copió la fuente original `FuenteSara-Regular.otf` a `wwwroot/fonts/` y la textura original a `wwwroot/img/`.
- Según la usuaria, FuenteSara fue creada manualmente por ella. No tratarla como una fuente de terceros ni descartarla por falta de una licencia externa. Perpetua no estaba incluida en los recursos; CSS usa una pila serif de respaldo.

## 5. Verificación del Bloque 1

La usuaria informó que la entrega del Bloque 1 compiló correctamente, todas las pruebas finalizaron bien y las funciones probadas (incluida la creación del primer administrador y el acceso a la aplicación) funcionan en su equipo.

La creación del administrador quedó guardada en `pos.usuarios`. La usuaria no grabó evidencia audiovisual del primer registro; puede repetir el flujo en una base de datos de demostración o preparar una evidencia posterior sin afectar el estado actual.

## 6. Bloque 2 implementado en código

### 6.1 Catálogo

- Servicios de aplicación e infraestructura para categorías y productos.
- Pantalla `/categorias`: búsqueda, alta, edición, listado, estado y reactivación.
- Pantalla `/productos`: búsqueda por SKU/nombre/descripción, filtro por categoría, alta, edición, estado y reactivación.
- La existencia se muestra como dato de solo lectura. No puede modificarse en el CRUD; debe cambiarse desde movimientos de inventario.
- Categorías con productos activos no se pueden desactivar.
- No se reutilizan nombres ni SKU que estén registrados, aunque el registro anterior esté inactivo, debido a los índices UNIQUE del SQL.
- No se pueden crear productos en categorías inactivas ni reactivar productos cuya categoría esté inactiva.
- Validaciones de longitudes, valores no negativos y precisión decimal compatible con `numeric(12,2)` y `numeric(12,3)`.

### 6.2 Administración de usuarios

- Pantalla `/usuarios`, protegida para el rol Administrador.
- Alta, consulta, edición, cambio opcional de contraseña, activación y desactivación.
- Los roles se obtienen desde `pos.roles`; no hay IDs de rol codificados.
- Las contraseñas se hashean con `PasswordHasher<Usuario>`.
- No se permite desactivar la propia cuenta, cambiar el propio rol ni desactivar/degradar al último administrador activo.
- Las operaciones de estado y rol bloquean la tabla de usuarios dentro de una transacción para evitar carreras al proteger al último administrador.
- La cookie se revalida frente al estado y rol actual del usuario al autenticar nuevas solicitudes.
- El requisito de trazabilidad de acciones administrativas aún no está implementado; se conserva como trabajo posterior para mapear y utilizar `pos.auditoria` sin cambiar su estructura.

### 6.3 Archivos y servicios principales

- `Application/Catalogo/`: contratos y DTOs del catálogo.
- `Infrastructure/Catalogo/CatalogoService.cs`: consultas y operaciones de categorías y productos.
- `Application/Usuarios/`: contratos y DTOs de administración de usuarios.
- `Infrastructure/Usuarios/AdministracionUsuariosService.cs`: gestión de usuarios y salvaguardas.
- `Domain/Catalogo/`: reglas para actualizar y cambiar el estado de productos y categorías.
- `Domain/Seguridad/Usuario.cs`: actualización de datos y estado de usuario.
- `Web/Components/Pages/`: nuevas páginas `Productos.razor`, `Categorias.razor` y `Usuarios.razor`.
- `Web/Seguridad/ValidacionCookieUsuario.cs`: revalidación del usuario asociado a la cookie.
- `Web/wwwroot/css/app.css`: estilos de catálogo y administración, coherentes con la identidad visual existente.

## 7. Verificación del Bloque 2

**Verificación local confirmada por la usuaria:** la entrega del Bloque 2 compiló correctamente, las pruebas finalizaron satisfactoriamente y las pantallas se probaron de forma manual. No se dispone aquí de los conteos exactos de pruebas; no inventarlos. Si se modifica este bloque, volver a ejecutar:

```powershell
dotnet restore ZProduct.sln
dotnet build ZProduct.sln
dotnet test ZProduct.sln
dotnet run --project src/ZProduct.Web --launch-profile https
```

Pruebas manuales realizadas/criterios de regresión del Bloque 2:

1. Crear, editar, buscar, desactivar y reactivar categorías.
2. Confirmar que una categoría con productos activos no se puede desactivar.
3. Crear, editar, buscar, desactivar y reactivar productos.
4. Confirmar que SKU duplicado se rechaza y que la existencia no puede editarse desde el catálogo.
5. Confirmar que un cajero puede consultar productos, pero no ve acciones de administración; tampoco puede abrir `/categorias` ni `/usuarios`.
6. Crear y editar usuarios; confirmar que una contraseña nueva se almacena con hash y que dejarla vacía en edición conserva la anterior.
7. Confirmar que no se puede desactivar la cuenta propia ni eliminar el último administrador activo.
8. Desactivar un usuario que tenga sesión y comprobar que una nueva solicitud con su cookie es rechazada.

No es necesario compartir la contraseña ni el contenido de User Secrets para diagnosticar errores.

## 8. Decisiones que se mantienen

- .NET 10 y PostgreSQL 18.6.
- No usar ASP.NET Core Identity con su esquema predeterminado.
- Usar `PasswordHasher<TUser>` (decisión explícita de la usuaria).
- No crear contraseñas predeterminadas.
- No modificar `database/zpage.sql` ni generar migraciones.
- No incluir «Recordarme» ni recuperación de contraseña en este bloque.
- Mantener las capas actuales y evitar repositorios genéricos o abstracciones innecesarias.
- Resolver roles consultando sus nombres en `pos.roles`, nunca con IDs codificados.
- Los módulos sin implementación deben permanecer deshabilitados y no aparentar que funcionan.

**Nota de documentación SQL:** el comentario de `pos.usuarios.password_hash` menciona Argon2id/bcrypt, pero la implementación aprobada es `PasswordHasher<TUser>` de ASP.NET Core, basado en PBKDF2. No se cambió el SQL; mantener visible la discrepancia hasta que se autorice corregir solo el comentario.

## 9. Última actualización

- **Fecha:** 2 de diciembre de 2026.
- **Trabajo:** implementación de Bloque 2 (catálogo y administración de usuarios).
- **Cambios:** CRUD de categorías, productos y usuarios; filtros; activación/desactivación; validaciones; salvaguardas del último administrador; revalidación de cookie; estilos y pruebas unitarias de dominio.
- **SQL:** sin cambios intencionales.
- **Estado:** escrito; requiere restore, build, test y prueba manual local.


## 10. Bloque 3 implementado en código: ventas al contado e inventario

### 10.1 Alcance

- Página `/ventas`, accesible a Administrador y Cajero.
- Selección de productos activos con existencia disponible, carrito, cantidades, cálculo de subtotal/total, selección de método de pago y validación del efectivo recibido/cambio.
- Registro de venta al contado, detalle y pago.
- Historial de ventas recientes: el Administrador consulta ventas globales; el Cajero solo consulta las propias.
- Consulta e impresión desde el navegador de un comprobante interno no fiscal.
- Página `/inventario`, exclusiva del Administrador, con consulta de existencias, alerta de stock bajo, registro de entradas, salidas y ajustes, y listado reciente de movimientos.
- Auditoría append-only para ventas y movimientos manuales de inventario en `pos.auditoria`.

### 10.2 Integridad y concurrencia

- Venta, líneas, pago, salidas de inventario y auditoría se guardan dentro de una única transacción de PostgreSQL.
- Los productos implicados se consultan mediante `SELECT ... FOR UPDATE`, en orden ascendente de ID, para serializar ventas concurrentes que afecten las mismas existencias.
- Las cantidades se validan en el servicio y el dominio; no se admite inventario negativo.
- Se consolida cualquier línea repetida del mismo producto antes de crear `detalle_ventas`, respetando `uq_detalle_venta_producto`.
- Cada salida asociada a una venta se registra como `SALIDA`, con `referencia_tipo = 'VENTA'` y `referencia_id` igual al ID de la venta.
- Los movimientos manuales se guardan junto con la modificación de `productos.existencia` dentro de una transacción.

### 10.3 Decisiones de negocio que siguen pendientes

- **DP-01 Impuestos:** no se aplican importes de impuestos en este bloque. Los productos con `impuesto_id` asignado se bloquean al vender hasta definir cómo se interpreta el precio y qué tasas deben aplicarse. No se fija una tasa en código.
- **DP-02 Descuentos:** no se aplican descuentos; el total es calculado por el servidor desde los precios almacenados en el catálogo.
- **DP-03 Crédito:** queda fuera del Bloque 3. No se asumen límites, vencimientos ni bloqueos por mora.
- **DP-04 Devoluciones/anulaciones:** no se implementan aún; las ventas no se borran.
- **DP-05 Turnos de caja:** `turno_id` permanece NULL; no se introduce apertura/cierre de caja sin decisión.
- **DP-06 Comprobantes:** se presenta e imprime un comprobante interno desde el navegador. No es comprobante fiscal ni se ha definido un formato térmico.
- **DP-08 Unidades:** el sistema admite la precisión numérica definida por el esquema (`numeric(12,3)`); las unidades y reglas de fraccionamiento siguen pendientes.
- **Ajustes:** como la tabla solo almacena cantidad positiva, un ajuste se registra con tipo `ENTRADA` o `SALIDA` según su sentido y `referencia_tipo = 'AJUSTE'`. El motivo conserva el sentido explícito. Esto permite mantener legible el kardex sin inventar cantidades negativas.

### 10.4 Archivos principales nuevos

- `Domain/Ventas/`: `Venta`, `DetalleVenta`, `PagoVenta`.
- `Domain/Inventario/MovimientoInventario.cs`.
- `Domain/Auditoria/RegistroAuditoria.cs`.
- `Application/Operaciones/`: DTOs y `IOperacionesService`.
- `Infrastructure/Operaciones/OperacionesService.cs`.
- Configuraciones EF Core para `ventas`, `detalle_ventas`, `pagos_venta`, `movimientos_inventario` y `auditoria`.
- `Web/Components/Pages/Ventas.razor` y `Inventario.razor`.
- `Web/Components/Shared/ComprobanteVista.razor`.

### 10.5 Estado de verificación del Bloque 3

**Verificación local confirmada por la usuaria:** después de corregir el nombre del método de impresión, retirar la dependencia redundante y resolver la advertencia nullable, la usuaria confirmó que restore, build, pruebas y ejecución funcionaron correctamente y sin errores. La prueba de integración que compara las columnas mapeadas con `information_schema` abarca también las cinco tablas mapeadas en ese bloque.

Comandos locales:

```powershell
dotnet restore ZProduct.sln
dotnet build ZProduct.sln
dotnet test ZProduct.sln
dotnet run --project src/ZProduct.Web --launch-profile https
```

Pruebas manuales mínimas:

1. Registrar una entrada de inventario y confirmar que la existencia aumenta y aparece un movimiento.
2. Intentar una salida superior a la existencia y confirmar que se rechaza sin modificar stock ni crear un movimiento.
3. Registrar una venta en efectivo, primero con efectivo insuficiente (debe rechazarse) y luego con monto suficiente (debe calcular cambio).
4. Confirmar en PostgreSQL que encabezado, detalle, pago, movimiento de salida y auditoría existen para la misma venta.
5. Verificar que la existencia disminuyó exactamente por las cantidades vendidas.
6. Registrar pagos con tarjeta/transferencia y confirmar que no guardan monto recibido ni cambio.
7. Confirmar que el Cajero solo ve sus propias ventas y no puede acceder a `/inventario`.
8. Imprimir o guardar el comprobante desde el navegador y confirmar que se imprime solo el comprobante.
9. Intentar vender una cantidad superior a la existencia, incluso con dos sesiones abiertas; nunca debe quedar stock negativo.
10. Confirmar que un producto con `impuesto_id` no nulo no se vende hasta que DP-01 se resuelva.

El SQL no se modifica. No ejecutar de nuevo `zpage.sql` ni crear migraciones.

## 11. Última actualización

- **Fecha:** 2 de diciembre de 2026.
- **Bloque 2:** verificado y aprobado por la usuaria.
- **Bloque 3:** verificado y aprobado por la usuaria; compilación, pruebas y ejecución correctas.
- **SQL:** sin cambios intencionales.


## 12. Correcciones de compilación posteriores a la primera entrega del Bloque 3

La usuaria informó el siguiente resultado de compilación local: un error CS0103 en `Ventas.razor` y tres advertencias (NU1510 repetida en restore/build y CS8600). Se corrigieron los puntos reportados:

- El botón de impresión ahora invoca `ImprimirComprobanteAsync`, método ya definido en el componente.
- Se eliminó la referencia explícita a `Microsoft.Extensions.Configuration.Abstractions` de `ZProduct.Infrastructure.csproj`, ya disponible mediante el framework de ASP.NET Core referenciado por el proyecto.
- Se comprobó explícitamente el resultado nullable de `SingleOrDefaultAsync` antes de asignarlo a la variable `Usuario`, eliminando la conversión nullable advertida en `AdministracionUsuariosService.cs`.

**Estado:** la usuaria confirmó posteriormente que la versión corregida compiló y ejecutó todas las pruebas sin errores.


## 13. Bloque 4 implementado en código: clientes, proveedores, crédito y cobranza

### 13.1 Gestión comercial

- Página `/clientes`, exclusiva del Administrador: alta, consulta, edición, activación/desactivación, datos de contacto, límite de crédito opcional y saldo pendiente agregado.
- Página `/proveedores`, exclusiva del Administrador: alta, consulta, edición y activación/desactivación de datos de contacto.
- La gestión de proveedores conserva únicamente la ficha de contacto. No implementa compras ni recepción de mercancía; eso sigue sujeto a DP-09.
- Las modificaciones relevantes de clientes y proveedores generan registros en `pos.auditoria`.

### 13.2 Ventas a crédito

- La pantalla `/ventas` permite elegir entre Contado y Crédito.
- La venta a crédito exige un cliente activo, puede conservar una fecha de vencimiento opcional y crea una cuenta por cobrar.
- La venta, el detalle, la salida de inventario, la cuenta por cobrar y la auditoría se guardan dentro de la misma transacción PostgreSQL.
- Las ventas a crédito no crean un registro en `pos.pagos_venta`; el cobro se registra posteriormente como abono.
- El comprobante interno indica modalidad, cliente y estado de cobro.
- Las cuentas por cobrar de los cajeros quedan limitadas a sus propias ventas; el Administrador puede consultar todas.

### 13.3 Regla de límite de crédito y vencimiento

- `clientes.limite_credito` es opcional. `NULL` significa que el cliente no tiene límite configurado, tal como indica el comentario del SQL.
- Cuando existe un límite, el servidor comprueba que la deuda pendiente actual más el importe de la nueva venta no lo supere.
- La fila del cliente se bloquea durante la creación de una venta a crédito para serializar ventas concurrentes que afecten el mismo límite.
- `cuentas_por_cobrar.fecha_vencimiento` es opcional y se captura solo si el operador la introduce. No se inventa un plazo predeterminado.
- No se bloquean automáticamente clientes por mora ni se aplican intereses, recargos o límites por defecto. Esas políticas siguen pendientes de validación dentro de DP-03.

### 13.4 Abonos y cuentas por cobrar

- Página `/cuentas-por-cobrar`, accesible a Administrador y Cajero.
- Consulta de cuentas pendientes, pagadas o todas; búsqueda por cliente o número de venta.
- Registro de abonos parciales o totales mediante efectivo, tarjeta, transferencia u otro, con referencia opcional.
- Un abono no puede superar el saldo pendiente. Al llegar a cero, la cuenta cambia a `PAGADA`.
- El registro de abono, la actualización del saldo y la auditoría se guardan en una transacción.
- La cuenta se bloquea con `SELECT ... FOR UPDATE` mientras se procesa el abono para impedir que operaciones concurrentes sobrepasen el saldo.
- Los abonos son append-only en la interfaz: no se editan ni eliminan. La anulación/corrección requiere definir el procedimiento correspondiente y queda fuera del bloque.
- El Cajero solo puede consultar y cobrar cuentas generadas por sus propias ventas; el Administrador tiene acceso global.

### 13.5 Modelo y persistencia

Se añadieron entidades y mapeos EF Core para las cuatro tablas existentes:

- `pos.clientes` → `Domain/Comercial/Cliente.cs`.
- `pos.proveedores` → `Domain/Comercial/Proveedor.cs`.
- `pos.cuentas_por_cobrar` → `Domain/CuentasPorCobrar/CuentaPorCobrar.cs`.
- `pos.abonos` → `Domain/CuentasPorCobrar/Abono.cs`.

También se añadió la relación de `ventas.cliente_id` con `pos.clientes` y los respectivos contratos/servicios de Application e Infrastructure. No se creó ninguna tabla.

### 13.6 Pruebas añadidas y verificación pendiente

Se añadieron pruebas unitarias para:

1. Rechazar una venta a crédito sin cliente.
2. Conservar modalidad y cliente de una venta a crédito.
3. Aceptar un cliente sin límite configurado (`NULL`).
4. Rechazar límites de crédito negativos o con más de dos decimales.
5. Conservar una fecha de vencimiento opcional.
6. Reducir el saldo con un abono parcial.
7. Marcar la cuenta como pagada con un abono completo.
8. Rechazar abonos superiores al saldo.
9. Rechazar nuevos abonos en cuentas pagadas.
10. Rechazar métodos de pago no admitidos.

La prueba de integración que compara las columnas de EF Core con `information_schema` abarcará las cuatro tablas nuevas y la relación de cliente en `ventas`.

**Estado:** implementación escrita y revisión estática de correspondencia de columnas realizada; pendiente restore, build, tests y pruebas manuales locales. Este entorno no dispone del SDK de .NET ni de PostgreSQL, por lo que no se afirma que compila.

Pruebas manuales mínimas después de compilar:

1. Crear un cliente sin límite de crédito y otro con límite definido.
2. Crear y editar proveedores; comprobar que solo Administrador tiene acceso.
3. Realizar una venta a crédito con cliente activo y verificar creación de la venta, detalle, salida de inventario, cuenta por cobrar y auditoría.
4. Intentar una venta a crédito sin cliente o con cliente inactivo; debe rechazarse.
5. Intentar exceder el límite de crédito; debe rechazarse sin registrar venta ni consumir inventario.
6. Registrar un abono parcial y verificar el saldo restante.
7. Registrar el abono final y comprobar que la cuenta pasa a `PAGADA`.
8. Intentar un abono superior al saldo y comprobar que no se modifica la cuenta.
9. Verificar que el Cajero solo ve/cobra las cuentas de sus ventas y que el Administrador ve todas.
10. Confirmar que la venta al contado sigue funcionando igual que antes.

El SQL conserva su contenido original; no ejecutar de nuevo `zpage.sql` ni crear migraciones.

## 14. Última actualización

- **Fecha:** 2 de diciembre de 2026.
- **Bloque 3:** verificado y aprobado por la usuaria, sin errores de compilación o pruebas.
- **Bloque 4:** código implementado; pendiente verificación local.
- **SQL:** sin cambios. SHA-256 del SQL de referencia y de esta entrega: `f407c4c351968c01e8f755a57d492c5b65c6e211140876687bbb7d9152f00a83`.


## 15. Bloque 4: clientes, proveedores, ventas a crédito y cobranza

### 15.1 Alcance implementado

- `/clientes`: alta, edición, búsqueda y activación/desactivación de clientes; muestra límite de crédito opcional y deuda pendiente. Acceso de Administrador.
- `/proveedores`: alta, edición, búsqueda y activación/desactivación de contactos de proveedores. Acceso de Administrador. No registra órdenes de compra ni recepciones de mercancía (DP-09 permanece pendiente).
- `/ventas`: permite modalidad Contado o Crédito. La venta a crédito exige un cliente activo y genera automáticamente una cuenta por cobrar.
- `/cuentas-por-cobrar`: consulta de cuentas pendientes/pagadas, historial de abonos y registro de abonos parciales o totales. Administrador ve todas las cuentas; Cajero solo las originadas por sus propias ventas.

### 15.2 Reglas implementadas y alcance de DP-03

- `clientes.limite_credito` es opcional; `NULL` significa que no se configuró límite, según el comentario del SQL.
- Si hay límite, el servidor compara la deuda pendiente más la nueva venta y rechaza la operación si se excede. La fila del cliente se bloquea para serializar ventas a crédito concurrentes.
- `fecha_vencimiento` es opcional. No se asigna un plazo predeterminado ni se bloquea automáticamente a clientes por mora. No hay intereses ni recargos.
- Los abonos deben ser positivos, usar uno de los métodos permitidos por SQL y no superar el saldo pendiente. Al llegar el saldo a cero, la cuenta pasa a `PAGADA`.
- La cuenta se bloquea con `SELECT ... FOR UPDATE`; el abono, saldo y auditoría se guardan en una sola transacción.
- Los abonos no se editan ni se eliminan. La anulación o corrección queda pendiente de la definición de DP-04/S-03.
- Administrador y Cajero pueden registrar ventas a crédito y abonos; el Cajero solo puede consultar/cobrar cuentas de sus propias ventas. Las pantallas de mantenimiento de clientes/proveedores son exclusivas de Administrador.

### 15.3 Persistencia

Se añadieron modelos y configuraciones EF Core para las cuatro tablas SQL existentes: `clientes`, `proveedores`, `cuentas_por_cobrar` y `abonos`; también se mapeó `ventas.cliente_id`. No se añadieron tablas ni se modificó `database/zpage.sql`.

Se agregaron pruebas unitarias de dominio para: venta a crédito con cliente obligatorio, cliente con límite nulo, rechazo de límites negativos o con más de dos decimales, conservación de fecha de vencimiento, reducción de saldo por abono parcial/completo y rechazo de abonos inválidos.

### 15.4 Estado de verificación

**Estado: implementado en código; pendiente de verificación local.** La correspondencia estática de nombres de tablas y columnas se revisó contra `database/zpage.sql`, pero esta entrega no se ha compilado ni probado en un entorno .NET/PostgreSQL. No afirmar que compila hasta que la usuaria ejecute los comandos locales y confirme el resultado.

Pruebas manuales requeridas: registrar clientes con y sin límite; crear/editar/desactivar proveedores; probar ventas a crédito con cliente activo; validar rechazo por cliente inactivo o límite excedido; confirmar creación transaccional de venta/detalle/movimiento/CxC/auditoría; registrar abono parcial y completo; rechazar abono mayor que el saldo; comprobar alcance de Cajero y Administrador; repetir una venta al contado para comprobar que no hubo regresión.

**SQL de referencia:** SHA-256 conservado: `f407c4c351968c01e8f755a57d492c5b65c6e211140876687bbb7d9152f00a83`. No ejecutar nuevamente `zpage.sql`, no crear migraciones y no borrar datos.

### 15.5 Corrección de compilación: fecha de vencimiento en ventas

La primera compilación local del Bloque 4 reportó dos errores de tipos en `Ventas.razor` relacionados con el enlace del campo HTML `input type="date"`: una conversión incompatible entre `string` y `DateTime`, y otra entre `TimeOnly?` y `string`.

Se corrigió el enlace utilizando el componente Blazor `InputDate` con `TValue="DateOnly?"`, y la propiedad del componente ahora es `DateOnly?`. Esto coincide con el tipo de dominio `DateOnly?` y con la columna PostgreSQL `fecha_vencimiento` de tipo `date`. Se eliminó el parseo manual desde texto.

**Estado de esta corrección:** código actualizado y ZIP regenerado; pendiente que la usuaria repita restore, build y tests localmente. No se afirma que la corrección compile hasta recibir ese resultado.


## 16. Ajustes de usabilidad en cuentas por cobrar y navegación

La usuaria reportó tres problemas de interfaz después de probar el Bloque 4: dificultad para localizar la acción de abono con el Administrador, diferencia entre la deuda agregada mostrada al Cajero y las cuentas visibles en su módulo, y desbordamiento vertical del menú lateral en sesiones de Administrador.

Se aplicaron estos ajustes en la interfaz:

- La tabla de `/cuentas-por-cobrar` presenta una columna explícita de **Acciones**. La acción **Abonar** se destaca visualmente y la última columna queda fija durante el desplazamiento horizontal de la tabla.
- Al abrir el detalle de una cuenta pendiente también aparece un botón **Registrar abono** en el encabezado del detalle. Así el Administrador puede acceder a la cobranza desde la tabla o desde el detalle. La operación continúa validándose en el servicio y en PostgreSQL; no se debilitó la autorización del servidor.
- La página identifica el alcance de la vista: el Administrador consulta todas las cuentas; el Cajero solo consulta y cobra cuentas derivadas de sus propias ventas. Si una venta a crédito se hizo desde la cuenta del Administrador u otro Cajero, no aparece en la lista de ese Cajero.
- La tarjeta de selección de cliente en `/ventas` ahora aclara que la deuda mostrada es el saldo total agregado del cliente, mientras que la lista de cuentas del Cajero se limita a sus propias ventas. Esto explica por qué ambos importes/visibilidades no son equivalentes.
- El menú lateral usa un área de navegación con desplazamiento vertical interno; el pie **Sistema conectado** queda fijo al fondo y ya no debe quedar fuera de la altura visible del sidebar. En pantallas estrechas, el menú continúa como navegación horizontal.

**Regla de permisos conservada:** el alcance se mantiene conforme al documento de requisitos: el Administrador tiene consulta global de CxC; el Cajero consulta sus propias operaciones. El Cajero puede registrar abonos sobre las cuentas que sí tiene autorizadas. No se modificó el SQL ni se amplió el acceso a deudas de ventas de otros usuarios.

**Estado de esta corrección:** cambios de interfaz y CSS aplicados; pendiente restore, build, tests y prueba visual local por la usuaria. Este entorno no dispone del SDK de .NET, por lo que no se afirma que esta revisión haya compilado aquí.


## 17. Bloque 5: reportes operativos y comerciales

### 17.1 Alcance implementado

- Nueva página `/reportes`, accesible únicamente al rol Administrador.
- **Ventas:** filtros por rango de fechas, usuario vendedor, producto y modalidad. Presenta número de ventas completadas, importe, ticket promedio, número de líneas y desglose de cantidades e importes por producto. Se excluyen ventas con estado `ANULADA`. No se suman las cantidades de productos diferentes en un total general porque aún no hay catálogo de unidades homogéneas.
- **Inventario:** existencias actuales de productos activos, productos en mínimo o por debajo y kardex por rango de fechas, con filtro por producto. No se suma la existencia de productos distintos porque aún no hay catálogo de unidades homogéneas (unidad, libra, litro, etc.). Los indicadores de productos activos y bajo mínimo se calculan sobre todo el resultado filtrado, no solo sobre las primeras 1,000 filas visibles.
- **Cuentas por cobrar:** saldos pendientes agrupados por cliente, montos originales, abonos activos, saldo actual, antigüedad desde la creación y días de mora cuando hay fecha de vencimiento. Los indicadores y agrupaciones se calculan sobre todas las cuentas filtradas; la tabla de detalle está limitada a 1,000 filas.
- **Productos:** consulta de SKU, nombre, categoría, costo, precio, existencia, mínimo y estado; filtros por categoría, estado y texto. Los indicadores se calculan sobre todos los productos filtrados; la tabla está limitada a 1,000 filas.
- Impresión del reporte actual mediante `window.print()` y estilos `@media print`; el usuario puede elegir «Guardar como PDF» en el navegador. No se implementa generación de PDF en servidor.
- Los filtros de fecha convierten los límites del día comercial de `America/Santo_Domingo` a UTC antes de consultar `timestamptz`.
- Se limitan los listados extensos a 500 movimientos, 1,000 productos y 1,000 cuentas de detalle en esta versión MVP; los indicadores de inventario, catálogo y cobranza no dependen de esos límites visuales.
- El servicio comprueba en el servidor que el usuario exista, esté activo y conserve el rol Administrador; no depende solamente del atributo de autorización de la página.

### 17.2 Archivos incorporados

- `Application/Reportes/ModelosReportes.cs` y `IReportesService.cs`.
- `Infrastructure/Reportes/ReportesService.cs`.
- Registro DI de `IReportesService`.
- `Web/Components/Pages/Reportes.razor`.
- Estilos del bloque en `wwwroot/css/app.css` y enlace en `Layout/NavMenu.razor`.
- Pruebas de integración `ReportesPostgreSqlTests.cs` para ejecutar las consultas contra PostgreSQL y comprobar rechazo de usuario no administrador.

### 17.3 Estado de verificación

**Estado: implementado y revisado estáticamente; no compilado en este entorno, pendiente de validación local.** Este entorno no dispone del SDK .NET ni de PostgreSQL. Las pruebas de integración nuevas requieren la base `zpage` y User Secrets configurados, como las pruebas existentes.

En la revisión estática se corrigieron dos riesgos de interpretación: no se suman cantidades de productos con unidades de medida potencialmente diferentes, y los indicadores de inventario/catálogo/cobranza no dependen del límite de filas que se muestra en las tablas. El detalle visual de cuentas conserva un máximo de 1,000 filas; los consolidados de cobranza se calculan sobre todas las cuentas filtradas.

Comandos requeridos:

```powershell
dotnet restore ZProduct.sln
dotnet build ZProduct.sln
dotnet test ZProduct.sln
dotnet run --project src/ZProduct.Web --launch-profile https
```

Pruebas manuales: entrar a `/reportes` como Administrador; probar filtros de fecha, vendedor, producto y modalidad; revisar reportes de inventario, cuentas y catálogo frente a sus módulos; imprimir/guardar como PDF; comprobar que el Cajero no puede entrar directamente a `/reportes`.

El SQL no fue modificado ni se añadieron tablas o migraciones.


## 18. Estado y alcance que todavía falta

Los puntos siguientes provienen de las decisiones pendientes DP-01 a DP-10 y de los requisitos RF-15 a RF-21 del documento `docs/Analisis_Requisitos_POS.pdf`. Se distinguen las funciones necesarias para cerrar el MVP de las ampliaciones opcionales.

### 18.1 Pendiente para cerrar el MVP

1. **Impuestos / ITBIS (DP-01):** definir qué tasas se aplican, si el precio introducido incluye impuesto o se suma al precio, redondeo y configuración por producto. Mientras siga sin definirse, los productos con `impuesto_id` asignado se bloquean al vender.
2. **Descuentos (DP-02):** decidir si serán por producto, línea o venta, y qué rol puede autorizarlos. Hoy no se aplican descuentos.
3. **Anulaciones y devoluciones (RF-15 / DP-04):** definir devolución parcial o total, quién puede autorizarla, límites de tiempo, motivo, reintegro de efectivo/tarjeta/transferencia, tratamiento de ventas a crédito con abonos y efecto en stock. El SQL actual registra motivo/usuario/fecha de anulación de la venta y movimientos de inventario, pero no posee un registro completo de reembolsos ni una tabla de cantidades devueltas por línea. No implementar reembolsos parciales suponiendo que `pagos_venta` puede representar dinero saliente: su `monto` debe ser positivo y no tiene estado de reversión. Una solución íntegra para devoluciones puede requerir ampliar el esquema y obtener autorización antes de tocar SQL.
4. **Turnos de caja (DP-05 / RF-21):** decidir apertura, fondo inicial, cierre, efectivo esperado, arqueo, diferencias, y si abonos/ventas entran en el cálculo de efectivo. Existe `pos.turnos_caja`, pero no está conectada al flujo operativo ni a las ventas (`turno_id` se mantiene NULL).
5. **Revisión de auditoría (RF-22 / RNF-08):** verificar que cada operación sensible relevante deje actor, fecha, acción y referencia; completar la cobertura en mantenimiento y correcciones donde falte.
6. **Pruebas de aceptación y regresión:** ejecutar todos los casos de los bloques 1–5 en una base de pruebas y comprobar accesos de ambos roles, transacciones, saldos, inventario y reportes.

### 18.2 Importante, pero puede quedar como ampliación del MVP

- **Comprobantes (DP-06 / RF-20):** impresión desde navegador ya existe para comprobantes internos y se añadió impresión de reportes. Sigue pendiente decidir formato térmico y/o PDF dedicado. Facturación electrónica y DGII están fuera del alcance inicial.
- **Identificación (DP-07):** el POS usa búsqueda por texto/SKU; lector de código de barras no está implementado.
- **Unidades (DP-08):** cantidades admiten precisión numérica de hasta tres decimales, pero no existe catálogo de unidades (unidad, libra, litro, etc.) ni reglas específicas de venta por peso/volumen.
- **Compras y recepción (DP-09):** se mantiene la ficha CRUD de proveedores, pero no órdenes de compra, facturas de proveedor, costos de recepción ni entrada de inventario vinculada a compras.
- **Despliegue (DP-10):** falta decidir alojamiento, dominio, HTTPS, número de usuarios simultáneos, política de backup/restore y configuración segura de producción. La aplicación sigue orientada a ejecución local.
- **Importación inicial de inventario:** no hay asistente de importación masiva desde CSV/Excel; se puede cargar el catálogo manualmente o preparar una importación controlada si se necesita.

### 18.3 Fuera del MVP según el documento de requisitos

- Contabilidad general y estados financieros oficiales.
- Nómina.
- Integración con bancos o pasarelas de pago.
- Facturación fiscal electrónica e integración DGII.
- Aplicaciones móviles nativas y operación offline.
- Múltiples sucursales y almacenes.

### 18.4 Siguiente secuencia recomendada

1. Verificar localmente Bloque 5 y corregir los errores de compilación o traducción EF Core que aparezcan.
2. Cerrar las decisiones de DP-01, DP-02 y DP-04 antes de implementar impuestos, descuentos, anulaciones y devoluciones.
3. Implementar flujo de anulación/reembolso con reglas aprobadas y, si se requiere, un cambio explícito del SQL.
4. Evaluar si turnos de caja son indispensables para la presentación/uso real; si sí, implementar apertura/cierre/arqueo.
5. Hacer regresión completa, revisar auditoría, respaldos y datos de demostración.
6. Preparar evidencias de presentación: repetir bootstrap en base de demostración si se desea grabar, capturar flujos, crear usuario cajero, producto, entrada de inventario, venta contado, venta a crédito, abono y reportes.

**Estado de continuidad:** los Bloques 1–4 y los ajustes de cobranza/navegación están confirmados por la usuaria como funcionales. El Bloque 5 está implementado en código y queda pendiente de compilación/prueba local. No se ha modificado `database/zpage.sql`.
