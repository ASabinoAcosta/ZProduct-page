-- ============================================================
-- 0. PREPARACIÓN
-- ============================================================

-- Extensión para gen_random_uuid() (solo si decides usar UUID).
-- La dejamos instalada aunque usemos bigint; no cuesta nada.
CREATE EXTENSION IF NOT EXISTS "pgcrypto";

-- Esquema dedicado. Aislar el proyecto en su propio schema
-- facilita backups parciales y evitar colisiones en DB compartidas.
CREATE SCHEMA IF NOT EXISTS pos;

-- Todo lo que sigue se crea dentro de "pos".
SET search_path TO pos, public;

-- ============================================================
-- 1. SEGURIDAD
-- ============================================================

CREATE TABLE roles (
    id           smallint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombre       varchar(50)  NOT NULL UNIQUE,
    descripcion  varchar(255),
    created_at   timestamptz  NOT NULL DEFAULT now(),
    updated_at   timestamptz  NOT NULL DEFAULT now()
);

COMMENT ON TABLE roles IS 'Catálogo de roles del sistema (Administrador, Cajero).';

CREATE TABLE usuarios (
    id             bigint       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombre         varchar(150) NOT NULL,
    username       varchar(50)  NOT NULL UNIQUE,
    email          varchar(150) UNIQUE,
    password_hash  varchar(255) NOT NULL,
    rol_id         smallint     NOT NULL REFERENCES roles(id) ON DELETE RESTRICT,
    activo         boolean      NOT NULL DEFAULT true,
    ultimo_acceso  timestamptz,
    created_at     timestamptz  NOT NULL DEFAULT now(),
    updated_at     timestamptz  NOT NULL DEFAULT now(),
    CONSTRAINT chk_usuarios_email CHECK (email IS NULL OR email LIKE '%@%')
);

COMMENT ON TABLE usuarios IS 'Usuarios del sistema. El hash de contraseña NUNCA va en claro.';
COMMENT ON COLUMN usuarios.password_hash IS 'Hash Argon2id o bcrypt (cost>=12).';

CREATE TABLE auditoria (
    id            bigint       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    usuario_id    bigint       NOT NULL REFERENCES usuarios(id) ON DELETE RESTRICT,
    accion        varchar(50)  NOT NULL,
    entidad       varchar(50)  NOT NULL,
    entidad_id    bigint,
    datos_antes   jsonb,
    datos_despues jsonb,
    ip            inet,
    fecha         timestamptz  NOT NULL DEFAULT now()
);

COMMENT ON TABLE auditoria IS 'Log append-only de operaciones sensibles (RNF-08, RF-22).';
COMMENT ON COLUMN auditoria.datos_antes IS 'Snapshot JSON del registro antes del cambio (NULL si es INSERT).';

-- ============================================================
-- 2. CATÁLOGO
-- ============================================================

CREATE TABLE categorias (
    id          bigint       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombre      varchar(100) NOT NULL UNIQUE,
    descripcion varchar(255),
    activo      boolean      NOT NULL DEFAULT true,
    created_at  timestamptz  NOT NULL DEFAULT now(),
    updated_at  timestamptz  NOT NULL DEFAULT now()
);

COMMENT ON TABLE categorias IS 'Categorías para clasificar productos.';

CREATE TABLE impuestos (
    id         smallint      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombre     varchar(50)   NOT NULL,
    tasa       numeric(5,4)  NOT NULL,
    activo     boolean       NOT NULL DEFAULT true,
    created_at timestamptz   NOT NULL DEFAULT now(),
    updated_at timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT chk_impuestos_tasa CHECK (tasa >= 0 AND tasa <= 1)
);

COMMENT ON TABLE impuestos IS 'Configuración de impuestos (ej. ITBIS 18% = 0.18). No se fija tasa en código.';

CREATE TABLE productos (
    id           bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    sku          varchar(50)   NOT NULL UNIQUE,
    nombre       varchar(150)  NOT NULL,
    descripcion  text,
    categoria_id bigint        NOT NULL REFERENCES categorias(id) ON DELETE RESTRICT,
    impuesto_id  smallint      REFERENCES impuestos(id) ON DELETE RESTRICT,
    costo        numeric(12,2) NOT NULL DEFAULT 0,
    precio       numeric(12,2) NOT NULL DEFAULT 0,
    existencia   numeric(12,3) NOT NULL DEFAULT 0,
    stock_minimo numeric(12,3) NOT NULL DEFAULT 0,
    activo       boolean       NOT NULL DEFAULT true,
    created_at   timestamptz   NOT NULL DEFAULT now(),
    updated_at   timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT chk_productos_costo    CHECK (costo >= 0),
    CONSTRAINT chk_productos_precio   CHECK (precio >= 0),
    CONSTRAINT chk_productos_existencia CHECK (existencia >= 0),
    CONSTRAINT chk_productos_minimo   CHECK (stock_minimo >= 0)
);

COMMENT ON TABLE productos IS 'Catálogo de productos con stock denormalizado (fuente de verdad: movimientos_inventario).';
COMMENT ON COLUMN productos.existencia IS 'Se sincroniza en la misma transacción que movimientos_inventario.';

CREATE TABLE clientes (
    id             bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombre         varchar(150)  NOT NULL,
    telefono       varchar(30),
    email          varchar(150),
    direccion      varchar(255),
    limite_credito numeric(12,2),
    activo         boolean       NOT NULL DEFAULT true,
    created_at     timestamptz   NOT NULL DEFAULT now(),
    updated_at     timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT chk_clientes_limite CHECK (limite_credito IS NULL OR limite_credito >= 0)
);

COMMENT ON TABLE clientes IS 'Clientes del negocio. limite_credito NULL = sin límite definido (DP-03).';

CREATE TABLE proveedores (
    id         bigint       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombre     varchar(150) NOT NULL,
    contacto   varchar(150),
    telefono   varchar(30),
    email      varchar(150),
    activo     boolean      NOT NULL DEFAULT true,
    created_at timestamptz  NOT NULL DEFAULT now(),
    updated_at timestamptz  NOT NULL DEFAULT now()
);

COMMENT ON TABLE proveedores IS 'Proveedores. Sin relación directa con ventas (compras fuera de alcance, DP-09).';

-- ============================================================
-- 3. CAJA
-- ============================================================

CREATE TABLE turnos_caja (
    id               bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    cajero_id        bigint        NOT NULL REFERENCES usuarios(id) ON DELETE RESTRICT,
    fecha_apertura   timestamptz   NOT NULL DEFAULT now(),
    fecha_cierre     timestamptz,
    fondo_inicial    numeric(12,2) NOT NULL DEFAULT 0,
    efectivo_esperado numeric(12,2),
    efectivo_contado numeric(12,2),
    diferencia       numeric(12,2),
    estado           varchar(15)   NOT NULL DEFAULT 'ABIERTO',
    created_at       timestamptz   NOT NULL DEFAULT now(),
    updated_at       timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT chk_turnos_estado CHECK (estado IN ('ABIERTO','CERRADO')),
    CONSTRAINT chk_turnos_cierre CHECK (fecha_cierre IS NULL OR fecha_cierre >= fecha_apertura)
);

COMMENT ON TABLE turnos_caja IS 'Turnos opcionales de caja (DP-05). Si no se usan, ventas.turno_id queda NULL.';

-- ============================================================
-- 4. VENTAS
-- ============================================================

CREATE TABLE ventas (
    id               bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    numero           varchar(20)   NOT NULL UNIQUE,
    fecha_hora       timestamptz   NOT NULL DEFAULT now(),
    cajero_id        bigint        NOT NULL REFERENCES usuarios(id) ON DELETE RESTRICT,
    cliente_id       bigint        REFERENCES clientes(id) ON DELETE RESTRICT,
    turno_id         bigint        REFERENCES turnos_caja(id) ON DELETE SET NULL,
    modalidad        varchar(10)   NOT NULL,
    subtotal         numeric(12,2) NOT NULL,
    descuento_total  numeric(12,2) NOT NULL DEFAULT 0,
    impuesto_total   numeric(12,2) NOT NULL DEFAULT 0,
    total            numeric(12,2) NOT NULL,
    estado           varchar(15)   NOT NULL DEFAULT 'COMPLETADA',
    motivo_anulacion varchar(255),
    anulada_por      bigint        REFERENCES usuarios(id) ON DELETE RESTRICT,
    anulada_at       timestamptz,
    created_at       timestamptz   NOT NULL DEFAULT now(),
    updated_at       timestamptz   NOT NULL DEFAULT now(),

    CONSTRAINT chk_ventas_modalidad CHECK (modalidad IN ('CONTADO','CREDITO')),
    CONSTRAINT chk_ventas_estado    CHECK (estado IN ('COMPLETADA','ANULADA')),
    CONSTRAINT chk_ventas_subtotal  CHECK (subtotal >= 0),
    CONSTRAINT chk_ventas_total     CHECK (total >= 0),
    CONSTRAINT chk_ventas_descuento CHECK (descuento_total >= 0),
    CONSTRAINT chk_ventas_impuesto  CHECK (impuesto_total >= 0),

    -- RN-03: si es CREDITO debe tener cliente
    CONSTRAINT chk_ventas_credito_cliente CHECK (
        modalidad <> 'CREDITO' OR cliente_id IS NOT NULL
    ),

    -- RN-07: si está anulada, debe tener motivo y usuario
    CONSTRAINT chk_ventas_anulacion CHECK (
        estado <> 'ANULADA' OR (motivo_anulacion IS NOT NULL AND anulada_por IS NOT NULL AND anulada_at IS NOT NULL)
    )
);

COMMENT ON TABLE ventas IS 'Encabezado de ventas. Nunca se borran (RN-07): se anulan.';
COMMENT ON COLUMN ventas.numero IS 'Número visible al cliente. Se genera con secuencia (Bloque 9).';

CREATE TABLE detalle_ventas (
    id              bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    venta_id        bigint        NOT NULL REFERENCES ventas(id) ON DELETE CASCADE,
    producto_id     bigint        NOT NULL REFERENCES productos(id) ON DELETE RESTRICT,
    cantidad        numeric(12,3) NOT NULL,
    precio_unitario numeric(12,2) NOT NULL,
    descuento_linea numeric(12,2) NOT NULL DEFAULT 0,
    impuesto_monto  numeric(12,2) NOT NULL DEFAULT 0,
    importe_linea   numeric(12,2) NOT NULL,

    CONSTRAINT chk_detalle_cantidad  CHECK (cantidad > 0),
    CONSTRAINT chk_detalle_precio    CHECK (precio_unitario >= 0),
    CONSTRAINT chk_detalle_descuento CHECK (descuento_linea >= 0),
    CONSTRAINT chk_detalle_impuesto  CHECK (impuesto_monto >= 0),
    CONSTRAINT chk_detalle_importe   CHECK (importe_linea >= 0),
    CONSTRAINT uq_detalle_venta_producto UNIQUE (venta_id, producto_id)
);

COMMENT ON TABLE detalle_ventas IS 'Líneas de venta. precio_unitario es snapshot histórico.';
COMMENT ON COLUMN detalle_ventas.precio_unitario IS 'NO se actualiza si el producto cambia de precio después.';

CREATE TABLE pagos_venta (
    id             bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    venta_id       bigint        NOT NULL REFERENCES ventas(id) ON DELETE CASCADE,
    metodo_pago    varchar(20)   NOT NULL,
    monto          numeric(12,2) NOT NULL,
    monto_recibido numeric(12,2),
    cambio         numeric(12,2),
    referencia     varchar(100),
    usuario_id     bigint        NOT NULL REFERENCES usuarios(id) ON DELETE RESTRICT,
    fecha          timestamptz   NOT NULL DEFAULT now(),

    CONSTRAINT chk_pagos_metodo  CHECK (metodo_pago IN ('EFECTIVO','TARJETA','TRANSFERENCIA','OTRO')),
    CONSTRAINT chk_pagos_monto   CHECK (monto > 0),
    CONSTRAINT chk_pagos_recibido CHECK (monto_recibido IS NULL OR monto_recibido >= 0),
    CONSTRAINT chk_pagos_cambio  CHECK (cambio IS NULL OR cambio >= 0),

    -- RF-11: si hay monto_recibido, debe haber cambio
    CONSTRAINT chk_pagos_efectivo CHECK (
        metodo_pago <> 'EFECTIVO'
        OR (monto_recibido IS NOT NULL AND cambio IS NOT NULL AND monto_recibido >= monto)
    )
);

COMMENT ON TABLE pagos_venta IS 'Pagos al momento de la venta (contado).';

-- ============================================================
-- 5. CUENTAS POR COBRAR
-- ============================================================

CREATE TABLE cuentas_por_cobrar (
    id                bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    cliente_id        bigint        NOT NULL REFERENCES clientes(id) ON DELETE RESTRICT,
    venta_id          bigint        NOT NULL UNIQUE REFERENCES ventas(id) ON DELETE RESTRICT,
    monto_original    numeric(12,2) NOT NULL,
    saldo_pendiente   numeric(12,2) NOT NULL,
    fecha_creacion    timestamptz   NOT NULL DEFAULT now(),
    fecha_vencimiento date,
    estado            varchar(15)   NOT NULL DEFAULT 'PENDIENTE',
    created_at        timestamptz   NOT NULL DEFAULT now(),
    updated_at        timestamptz   NOT NULL DEFAULT now(),

    CONSTRAINT chk_cxc_monto  CHECK (monto_original > 0),
    CONSTRAINT chk_cxc_saldo  CHECK (saldo_pendiente >= 0 AND saldo_pendiente <= monto_original),
    CONSTRAINT chk_cxc_estado CHECK (estado IN ('PENDIENTE','PAGADA','ANULADA'))
);

COMMENT ON TABLE cuentas_por_cobrar IS 'Saldo pendiente de ventas a crédito. Relación 1:1 con venta.';

CREATE TABLE abonos (
    id                      bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    cuenta_por_cobrar_id    bigint        NOT NULL REFERENCES cuentas_por_cobrar(id) ON DELETE RESTRICT,
    monto                   numeric(12,2) NOT NULL,
    metodo_pago             varchar(20)   NOT NULL,
    referencia              varchar(100),
    usuario_id              bigint        NOT NULL REFERENCES usuarios(id) ON DELETE RESTRICT,
    fecha                   timestamptz   NOT NULL DEFAULT now(),
    estado                  varchar(15)   NOT NULL DEFAULT 'ACTIVO',

    CONSTRAINT chk_abonos_monto  CHECK (monto > 0),
    CONSTRAINT chk_abonos_metodo CHECK (metodo_pago IN ('EFECTIVO','TARJETA','TRANSFERENCIA','OTRO')),
    CONSTRAINT chk_abonos_estado CHECK (estado IN ('ACTIVO','ANULADO'))
);

COMMENT ON TABLE abonos IS 'Pagos parciales/totales de CxC. Append-only: se anulan, no se borran.';

-- ============================================================
-- 5.1 REEMBOLSOS POR ANULACIÓN TOTAL
-- ============================================================

CREATE TABLE reembolsos (
    id                bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    venta_id          bigint        NOT NULL REFERENCES ventas(id) ON DELETE RESTRICT,
    pago_venta_id     bigint        REFERENCES pagos_venta(id) ON DELETE RESTRICT,
    abono_id          bigint        REFERENCES abonos(id) ON DELETE RESTRICT,
    monto             numeric(12,2) NOT NULL,
    metodo_reembolso  varchar(20)   NOT NULL,
    motivo            varchar(255)  NOT NULL,
    usuario_id        bigint        NOT NULL REFERENCES usuarios(id) ON DELETE RESTRICT,
    fecha             timestamptz   NOT NULL DEFAULT now(),

    CONSTRAINT chk_reembolsos_monto CHECK (monto > 0),
    CONSTRAINT chk_reembolsos_metodo CHECK (
        metodo_reembolso IN ('EFECTIVO','TARJETA','TRANSFERENCIA','OTRO')
    ),
    CONSTRAINT chk_reembolsos_origen CHECK (
        (pago_venta_id IS NOT NULL AND abono_id IS NULL) OR
        (pago_venta_id IS NULL AND abono_id IS NOT NULL)
    ),
    CONSTRAINT chk_reembolsos_motivo CHECK (length(trim(motivo)) > 0)
);

COMMENT ON TABLE reembolsos IS 'Registro append-only de dinero devuelto al anular una venta. Cada reembolso referencia el pago o abono original.';
COMMENT ON COLUMN reembolsos.metodo_reembolso IS 'Método del cobro original utilizado como vía de devolución en el MVP.';

-- ============================================================
-- 6. INVENTARIO
-- ============================================================

CREATE TABLE movimientos_inventario (
    id              bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    producto_id     bigint        NOT NULL REFERENCES productos(id) ON DELETE RESTRICT,
    tipo            varchar(20)   NOT NULL,
    cantidad        numeric(12,3) NOT NULL,
    motivo          varchar(255)  NOT NULL,
    referencia_tipo varchar(20),
    referencia_id   bigint,
    usuario_id      bigint        NOT NULL REFERENCES usuarios(id) ON DELETE RESTRICT,
    fecha           timestamptz   NOT NULL DEFAULT now(),
    created_at      timestamptz   NOT NULL DEFAULT now(),

    CONSTRAINT chk_mov_tipo     CHECK (tipo IN ('ENTRADA','SALIDA','AJUSTE')),
    CONSTRAINT chk_mov_cantidad CHECK (cantidad > 0)
);

COMMENT ON TABLE movimientos_inventario IS 'Kardex append-only. Nunca se actualiza ni borra (RN-08).';
COMMENT ON COLUMN movimientos_inventario.referencia_tipo IS 'VENTA, ANULACION, AJUSTE, etc.';

-- ============================================================
-- 7. ÍNDICES
-- ============================================================

-- Reportes de ventas por fecha (RF-14, RF-16)
CREATE INDEX idx_ventas_fecha         ON ventas (fecha_hora DESC);
CREATE INDEX idx_ventas_cajero_fecha  ON ventas (cajero_id, fecha_hora DESC);
CREATE INDEX idx_ventas_cliente       ON ventas (cliente_id) WHERE cliente_id IS NOT NULL;
CREATE INDEX idx_ventas_estado        ON ventas (estado);

-- Reportes por producto (RF-16, RF-19)
CREATE INDEX idx_detalle_producto     ON detalle_ventas (producto_id);
CREATE INDEX idx_detalle_venta        ON detalle_ventas (venta_id); -- ya cubierto por UNIQUE, pero explícito

-- Kardex / reporte de inventario (RF-17)
CREATE INDEX idx_mov_producto_fecha   ON movimientos_inventario (producto_id, fecha DESC);
CREATE INDEX idx_mov_tipo_fecha       ON movimientos_inventario (tipo, fecha DESC);
CREATE INDEX idx_mov_referencia       ON movimientos_inventario (referencia_tipo, referencia_id);

-- Productos bajo mínimo (RF-09): índice parcial, solo indexa lo que importa
CREATE INDEX idx_productos_bajo_min   ON productos (existencia)
    WHERE activo = true AND existencia <= stock_minimo;

-- CxC pendientes (RF-18): índice parcial para reportes
CREATE INDEX idx_cxc_cliente_estado   ON cuentas_por_cobrar (cliente_id, estado);
CREATE INDEX idx_cxc_saldo_pendiente  ON cuentas_por_cobrar (saldo_pendiente)
    WHERE saldo_pendiente > 0;

-- Abonos por cuenta (RF-13)
CREATE INDEX idx_abonos_cuenta        ON abonos (cuenta_por_cobrar_id, fecha DESC);

-- Reembolsos vinculados a anulaciones (una devolución por cobro original).
CREATE INDEX idx_reembolsos_venta_fecha ON reembolsos (venta_id, fecha DESC);
CREATE UNIQUE INDEX uq_reembolsos_pago ON reembolsos (pago_venta_id)
    WHERE pago_venta_id IS NOT NULL;
CREATE UNIQUE INDEX uq_reembolsos_abono ON reembolsos (abono_id)
    WHERE abono_id IS NOT NULL;

-- Auditoría (RNF-08)
CREATE INDEX idx_auditoria_entidad    ON auditoria (entidad, entidad_id);
CREATE INDEX idx_auditoria_usuario    ON auditoria (usuario_id, fecha DESC);

-- Productos por categoría (RF-19)
CREATE INDEX idx_productos_categoria  ON productos (categoria_id) WHERE activo = true;

-- ============================================================
-- 8. TRIGGERS DE updated_at
-- ============================================================

-- Función reutilizable: actualiza updated_at al hacer UPDATE.
CREATE OR REPLACE FUNCTION fn_set_updated_at()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    NEW.updated_at = now();
    RETURN NEW;
END;
$$;

-- Aplicar el trigger a cada tabla que tenga updated_at.
DO $$
DECLARE
    t text;
BEGIN
    FOREACH t IN ARRAY ARRAY[
        'roles','usuarios','categorias','impuestos','productos',
        'clientes','proveedores','turnos_caja','ventas','cuentas_por_cobrar'
    ]
    LOOP
        EXECUTE format(
            'CREATE TRIGGER trg_%I_updated_at
             BEFORE UPDATE ON %I
             FOR EACH ROW EXECUTE FUNCTION fn_set_updated_at();',
            t, t
        );
    END LOOP;
END;
$$;

-- ============================================================
-- 9. SECUENCIA DE NÚMERO DE VENTA
-- ============================================================

CREATE SEQUENCE seq_venta_numero START WITH 1 INCREMENT BY 1;

-- Función que la app llamará para obtener el próximo número.
-- (También se puede hacer con SELECT nextval('seq_venta_numero') desde EF Core.)
COMMENT ON SEQUENCE seq_venta_numero IS 'Genera el número visible de venta (V-000001, V-000002...).';

-- ============================================================
-- 10. SEED INICIAL
-- ============================================================

-- Roles
INSERT INTO roles (nombre, descripcion) VALUES
    ('Administrador', 'Acceso total: configuración, usuarios, reportes globales.'),
    ('Cajero',        'Acceso a caja: ventas, cobros, consulta de sus operaciones.');

-- Impuesto por defecto (ITBIS 18%) -- DP-01, configurable
INSERT INTO impuestos (nombre, tasa) VALUES
    ('ITBIS 18%', 0.1800),
    ('Exento',    0.0000);

-- Configuración inicial
CREATE TABLE configuracion (
    clave       varchar(80) PRIMARY KEY,
    valor       text        NOT NULL,
    tipo        varchar(20) NOT NULL,
    descripcion varchar(255)
);

INSERT INTO configuracion (clave, valor, tipo, descripcion) VALUES
    ('permitir_stock_negativo', 'false', 'bool',   'Si true, se permite vender sin stock (RN-02).'),
    ('redondeo_decimales',      '2',     'int',    'Decimales a los que se redondea el dinero (RN-06).'),
    ('moneda',                  'DOP',   'string', 'Código ISO de la moneda.'),
    ('zona_horaria',            'America/Santo_Domingo', 'string', 'Zona para reportes.');

-- ============================================================
-- 11. VERIFICACIÓN
-- ============================================================

-- Listar tablas creadas
SELECT table_name
FROM information_schema.tables
WHERE table_schema = 'pos'
ORDER BY table_name;

-- Contar FKs por tabla
SELECT
    tc.table_name,
    COUNT(*) AS fk_count
FROM information_schema.table_constraints tc
WHERE tc.constraint_type = 'FOREIGN KEY'
  AND tc.table_schema = 'pos'
GROUP BY tc.table_name
ORDER BY tc.table_name;

-- Verificar triggers
SELECT event_object_table AS tabla, trigger_name
FROM information_schema.triggers
WHERE trigger_schema = 'pos'
ORDER BY event_object_table;

-- Verificar CHECKs
SELECT conrelid::regclass AS tabla, conname AS constraint_name
FROM pg_constraint
WHERE contype = 'c'
  AND connamespace = 'pos'::regnamespace
ORDER BY 1, 2;


