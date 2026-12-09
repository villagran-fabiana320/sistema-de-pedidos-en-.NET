-- =====================================================================
-- 04_logistica.sql
-- Esquema de base de datos del servicio Logística
-- Sistema de Pedidos TiendaNorte
-- =====================================================================

-- 1) Crear el esquema
CREATE SCHEMA IF NOT EXISTS logistica;

-- =====================================================================
-- 2) Secuencia para generar IDs de envío (E-000001, E-000002, ...)
-- =====================================================================
CREATE SEQUENCE IF NOT EXISTS logistica.seq_envios
    START WITH 1
    INCREMENT BY 1;

-- =====================================================================
-- 3) Tabla: logistica.envios
-- Registra cada intento de programación de envío
-- =====================================================================
CREATE TABLE IF NOT EXISTS logistica.envios (
    envio_id                  VARCHAR(50) PRIMARY KEY,
    pedido_id                 UUID NOT NULL,
    saga_id                   UUID NOT NULL,
    estado                    VARCHAR(20) NOT NULL,   -- Programado / Anulado
    calle                     VARCHAR(200) NOT NULL,
    numero                    VARCHAR(20) NOT NULL,
    ciudad                    VARCHAR(100) NOT NULL,
    codigo_postal             VARCHAR(20) NOT NULL,
    fecha_despacho            DATE NULL,
    fecha_estimada_entrega    DATE NULL,
    codigo_seguimiento        VARCHAR(50) NULL,
    fecha_utc                 TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_envios_pedido_id
    ON logistica.envios (pedido_id);

CREATE INDEX IF NOT EXISTS ix_envios_fecha_despacho
    ON logistica.envios (fecha_despacho);

-- =====================================================================
-- 4) Tabla auxiliar: logistica.cupo_diario
-- Controla cuántos envíos se pueden programar por día (regla SIN_CUPO)
-- =====================================================================
CREATE TABLE IF NOT EXISTS logistica.cupo_diario (
    fecha            DATE PRIMARY KEY,
    cupo_maximo      INT NOT NULL DEFAULT 50,
    cupo_utilizado   INT NOT NULL DEFAULT 0
);

-- =====================================================================
-- 5) Tabla: logistica.mensajes_procesados
-- Idempotencia: evita procesar un mismo mensaje de RabbitMQ dos veces
-- =====================================================================
CREATE TABLE IF NOT EXISTS logistica.mensajes_procesados (
    message_id UUID PRIMARY KEY,
    fecha_utc  TIMESTAMPTZ NOT NULL DEFAULT now()
);
