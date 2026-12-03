-- ZProduct · Migración incremental 001
-- Añade trazabilidad de reembolsos para anulación total de ventas.
-- Ejecutar UNA sola vez en la base existente (zpage), mediante pgAdmin o psql.
-- No elimina ni modifica los datos actuales.

BEGIN;

CREATE TABLE IF NOT EXISTS pos.reembolsos (
    id                bigint        GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    venta_id          bigint        NOT NULL REFERENCES pos.ventas(id) ON DELETE RESTRICT,
    pago_venta_id     bigint        REFERENCES pos.pagos_venta(id) ON DELETE RESTRICT,
    abono_id          bigint        REFERENCES pos.abonos(id) ON DELETE RESTRICT,
    monto             numeric(12,2) NOT NULL,
    metodo_reembolso  varchar(20)   NOT NULL,
    motivo            varchar(255)  NOT NULL,
    usuario_id        bigint        NOT NULL REFERENCES pos.usuarios(id) ON DELETE RESTRICT,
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

CREATE INDEX IF NOT EXISTS idx_reembolsos_venta_fecha
    ON pos.reembolsos (venta_id, fecha DESC);
CREATE UNIQUE INDEX IF NOT EXISTS uq_reembolsos_pago
    ON pos.reembolsos (pago_venta_id) WHERE pago_venta_id IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS uq_reembolsos_abono
    ON pos.reembolsos (abono_id) WHERE abono_id IS NOT NULL;

COMMENT ON TABLE pos.reembolsos IS
    'Registro append-only de dinero devuelto al anular una venta. Cada reembolso referencia el pago o abono original.';
COMMENT ON COLUMN pos.reembolsos.metodo_reembolso IS
    'Método del cobro original utilizado como vía de devolución en el MVP.';

COMMIT;
