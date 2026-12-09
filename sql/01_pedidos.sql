-- =====================================================================
-- 01_pedidos.sql
-- Esquema de base de datos del servicio Pedidos.Api
-- Sistema de Pedidos TiendaNorte
-- =====================================================================

-- 1) Crear el esquema (la "carpeta" donde viven las tablas de Pedidos)
CREATE SCHEMA IF NOT EXISTS pedidos;

-- =====================================================================
-- 2) Tabla: pedidos.eventos
-- Guarda CADA cambio que le pasó a un pedido (Event Sourcing)
-- =====================================================================
CREATE TABLE IF NOT EXISTS pedidos.eventos (
    id          BIGSERIAL PRIMARY KEY,
    stream_id   UUID NOT NULL,                 -- Es el pedido_id
    version     INT NOT NULL,                  -- Orden del evento dentro del pedido (1, 2, 3...)
    tipo_evento VARCHAR(100) NOT NULL,          -- Ej: "PedidoCreado", "ItemAgregado"
    datos       JSONB NOT NULL,                 -- El contenido del evento en formato JSON
    fecha_utc   TIMESTAMPTZ NOT NULL DEFAULT now(),

    CONSTRAINT uq_eventos_stream_version UNIQUE (stream_id, version)
);

-- Índice para buscar rápido todos los eventos de un pedido
CREATE INDEX IF NOT EXISTS ix_eventos_stream_id
    ON pedidos.eventos (stream_id);

-- =====================================================================
-- 3) Tabla: pedidos.sagas
-- Guarda el estado de la orquestación (en qué paso está cada pedido)
-- =====================================================================
CREATE TABLE IF NOT EXISTS pedidos.sagas (
    saga_id             UUID PRIMARY KEY,
    pedido_id           UUID NOT NULL,
    estado              VARCHAR(50) NOT NULL,   -- Ej: "EnCurso", "Confirmado", "Rechazado"
    paso_actual         VARCHAR(50) NOT NULL,   -- Ej: "ReservandoStock", "Cobrando", "ProgramandoEnvio"
    datos               JSONB NOT NULL,         -- items, total, dirección, reservaId, pagoId, etc.
    error               VARCHAR(500) NULL,      -- Motivo del fallo si la saga se rechazó
    fecha_creacion      TIMESTAMPTZ NOT NULL DEFAULT now(),
    fecha_actualizacion TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Índice para buscar la saga de un pedido específico
CREATE INDEX IF NOT EXISTS ix_sagas_pedido_id
    ON pedidos.sagas (pedido_id);

-- =====================================================================
-- 4) Tabla: pedidos.saga_pasos
-- Guarda el historial de CADA paso que dio una saga (auditoría)
-- =====================================================================
CREATE TABLE IF NOT EXISTS pedidos.saga_pasos (
    id         BIGSERIAL PRIMARY KEY,
    saga_id    UUID NOT NULL REFERENCES pedidos.sagas (saga_id),
    nombre     VARCHAR(100) NOT NULL,   -- Ej: "ReservarStock", "Cobrar", "ProgramarEnvio"
    estado     VARCHAR(50) NOT NULL,    -- Ej: "Exitoso", "Fallido", "Compensado"
    motivo     VARCHAR(500) NULL,       -- Código de rechazo si falló (ej: "STOCK_INSUFICIENTE")
    resultado  JSONB NULL,              -- Respuesta completa del servicio (reservaId, codigoAutorizacion, etc.)
    fecha_utc  TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Índice para ver todos los pasos de una saga en orden
CREATE INDEX IF NOT EXISTS ix_saga_pasos_saga_id
    ON pedidos.saga_pasos (saga_id);

-- =====================================================================
-- 5) Tabla: pedidos.mensajes_procesados
-- Evita procesar el mismo mensaje de RabbitMQ dos veces (idempotencia)
-- =====================================================================
CREATE TABLE IF NOT EXISTS pedidos.mensajes_procesados (
    message_id UUID PRIMARY KEY,
    fecha_utc  TIMESTAMPTZ NOT NULL DEFAULT now()
);