# Operación y respaldos — ZProduct

Este documento describe cómo proteger y recuperar la base PostgreSQL del MVP. No se ejecuta automáticamente desde la aplicación.

## 1. Antes de presentar o modificar datos importantes

Genera un respaldo completo de `zpage`. El formato custom de `pg_dump` permite restaurar con `pg_restore` y conserva el esquema `pos`, sus tablas, datos, secuencias, índices y funciones incluidas en la base.

Desde PowerShell, en la carpeta `ZProduct`:

```powershell
.\scripts\Backup-ZProduct.ps1 -Database zpage -Username postgres
```

El script pide la contraseña de forma interactiva y la pasa temporalmente a las herramientas de PostgreSQL mediante la variable de entorno `PGPASSWORD`. No se guarda en el archivo `.ps1` ni en el ZIP.

Se crea un archivo `.dump` dentro de `backups/`. Mantén al menos una copia adicional en una ubicación segura distinta del equipo principal. El respaldo contiene información comercial y hashes de contraseñas: no lo publiques ni lo compartas sin protección.

## 2. Probar la restauración sin tocar la base original

La restauración debe probarse sobre una base nueva, nunca sobre la base de trabajo. El script de recuperación no elimina bases existentes y bloquea expresamente el destino `zpage`.

```powershell
.\scripts\Restore-ZProduct.ps1 -BackupFile ".\backups\zpage-AAAAMMDD-HHMMSS.dump" -TargetDatabase zpage_restore_test -Username postgres
```

El script solicita confirmación y crea `zpage_restore_test`. Si la restauración termina correctamente, revisa en pgAdmin que aparezca el esquema `pos`, las tablas y los registros esperados.

No cambies la cadena de conexión de la aplicación a la base restaurada hasta haber verificado el resultado. Si el objetivo es solo probar, conserva `zpage` como la base de trabajo.

## 3. Frecuencia práctica para el MVP

- Antes de importar productos o hacer una carga masiva.
- Antes de presentar una versión nueva que modifique datos.
- Al final de una jornada con operaciones reales, si el sistema se usa en el negocio.
- Antes de cualquier mantenimiento de PostgreSQL.

Para una operación comercial diaria, programa después un respaldo automatizado y una copia externa; este paquete solo proporciona una ejecución manual controlada.

## 4. Recuperación y límites

Un respaldo no se considera probado hasta restaurarlo y consultar datos en la base restaurada. Un archivo `.dump` existente por sí solo no demuestra que se pueda recuperar.

Los scripts necesitan las utilidades `pg_dump`, `createdb` y `pg_restore` de PostgreSQL disponibles en `PATH`, y un usuario con privilegios suficientes para leer o crear la base de datos.

Estos procedimientos son para PostgreSQL local/desarrollo. Antes de producción deben definirse alojamiento, acceso, cifrado/retención de respaldos, cuenta de servicio con privilegios mínimos y recuperación ante pérdida del equipo.


## 5. Migración incremental para reembolsos (Cierre MVP)

La versión actual añade `pos.reembolsos` para registrar los importes asociados a pagos y abonos cuando se anula una venta completa. La base ya existente no obtiene esta tabla automáticamente al reemplazar los archivos del proyecto.

1. Haz un backup completo de `zpage` y prueba restaurarlo en una base separada.
2. Cierra la aplicación.
3. Desde la carpeta `ZProduct`, ejecuta una sola vez:

```powershell
psql -v ON_ERROR_STOP=1 -U postgres -d zpage -f .\database\migrations\001_crear_reembolsos.sql
```

4. En pgAdmin ejecuta:

```sql
SELECT to_regclass('pos.reembolsos');
```

El resultado esperado es `pos.reembolsos`. La migración abre y confirma una transacción; ante un error, `ON_ERROR_STOP=1` hace que `psql` se detenga y PostgreSQL revierta la transacción abierta.

**No ejecutes nuevamente `database/zpage.sql` sobre `zpage` existente.** Ese archivo completo es para crear una instalación nueva. La migración incremental no borra ni actualiza registros de las tablas actuales.

## 6. Proceso de anulación total

- La anulación está reservada al Administrador y exige motivo.
- Antes de confirmar, verifica que los artículos fueron recuperados físicamente y están aptos para regresar al stock; verifica también que el efectivo o la devolución externa correspondiente a los cobros ya fue realmente gestionada. ZProduct solo asienta el registro; no mueve dinero ni realiza una devolución bancaria/tarjeta.
- Para contado, se registra un reembolso asociado a cada pago original.
- Para crédito, se registran reembolsos por los abonos recibidos, se anulan los abonos y se cancela la cuenta. El saldo no cobrado deja de ser exigible, pero no se registra como dinero devuelto.
- El inventario se reintegra con movimientos `ENTRADA` relacionados con la venta anulada.
- No se eliminan ventas, detalles, pagos, abonos ni movimientos históricos. La operación debe confirmarse en una transacción.
- El MVP admite anulación total, no devolución parcial. Prueba primero con datos de demostración.
