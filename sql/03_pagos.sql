-- =====================================================================
-- 03_pagos.sql
-- Esquema de base de datos del servicio Pagos
-- Sistema de Pedidos TiendaNorte
-- =====================================================================

-- 1) Crear el esquema
CREATE SCHEMA IF NOT EXISTS pagos;

-- =====================================================================
-- 2) Secuencia para generar IDs de pago (PG-000001, PG-000002, ...)
-- =====================================================================
CREATE SEQUENCE IF NOT EXISTS pagos.seq_pagos
    START WITH 1
    INCREMENT BY 1;

-- =====================================================================
-- 3) Tabla: pagos.pagos
-- Registra cada intento de cobro (aprobado, rechazado o reembolsado)
-- =====================================================================
CREATE TABLE IF NOT EXISTS pagos.pagos (
    pago_id              VARCHAR(50) PRIMARY KEY,
    pedido_id            UUID NOT NULL,
    saga_id              UUID NOT NULL,
    monto                NUMERIC(14,2) NOT NULL,
    estado               VARCHAR(20) NOT NULL,   -- Aprobado / Rechazado / Reembolsado
    motivo               VARCHAR(100) NULL,      -- DATOS_INVALIDOS, TARJETA_RECHAZADA, MONTO_EXCEDIDO
    tarjeta_ultimos4     CHAR(4) NULL,
    titular               VARCHAR(200) NULL,
    codigo_autorizacion  VARCHAR(50) NULL,
    fecha_utc            TIMESTAMPTZ NOT NULL DEFAULT now(),
    fecha_reembolso      TIMESTAMPTZ NULL
);

CREATE INDEX IF NOT EXISTS ix_pagos_pedido_id
    ON pagos.pagos (pedido_id);

-- =====================================================================
-- 4) Tabla: pagos.mensajes_procesados
-- Idempotencia: evita procesar un mismo mensaje de RabbitMQ dos veces
-- =====================================================================
CREATE TABLE IF NOT EXISTS pagos.mensajes_procesados (
    message_id UUID PRIMARY KEY,
    fecha_utc  TIMESTAMPTZ NOT NULL DEFAULT now()
);