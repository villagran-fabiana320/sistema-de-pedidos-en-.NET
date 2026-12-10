-- =====================================================================
-- 02_inventario.sql
-- Esquema de base de datos del servicio Inventario
-- Sistema de Pedidos TiendaNorte
-- =====================================================================

-- 1) Crear el esquema (la "carpeta" de Inventario)
CREATE SCHEMA IF NOT EXISTS inventario;

-- =====================================================================
-- 2) Secuencia para generar IDs de reserva (R-000001, R-000002, ...)
-- =====================================================================
CREATE SEQUENCE IF NOT EXISTS inventario.seq_reservas
    START WITH 1
    INCREMENT BY 1;

-- =====================================================================
-- 3) Tabla: inventario.productos
-- Catálogo de productos con su stock disponible
-- =====================================================================
CREATE TABLE IF NOT EXISTS inventario.productos (
    producto_id       VARCHAR(50) PRIMARY KEY,
    nombre            VARCHAR(200) NOT NULL,
    precio            NUMERIC(14,2) NOT NULL,
    stock_disponible  INT NOT NULL
);

-- =====================================================================
-- 4) Tabla: inventario.reservas
-- Cada vez que Pedidos pide "ReservarStock", se crea una fila acá
-- =====================================================================
CREATE TABLE IF NOT EXISTS inventario.reservas (
    reserva_id  VARCHAR(50) PRIMARY KEY,
    pedido_id   UUID NOT NULL,
    saga_id     UUID NOT NULL,
    estado      VARCHAR(20) NOT NULL,   -- "Activa" o "Liberada"
    fecha_utc   TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_reservas_pedido_id
    ON inventario.reservas (pedido_id);

-- =====================================================================
-- 5) Tabla: inventario.reserva_items
-- El detalle de QUÉ productos y cuánta cantidad tiene cada reserva
-- =====================================================================
CREATE TABLE IF NOT EXISTS inventario.reserva_items (
    reserva_id   VARCHAR(50) NOT NULL REFERENCES inventario.reservas (reserva_id),
    producto_id  VARCHAR(50) NOT NULL REFERENCES inventario.productos (producto_id),
    cantidad     INT NOT NULL,

    PRIMARY KEY (reserva_id, producto_id)
);

-- =====================================================================
-- 6) Tabla: inventario.mensajes_procesados
-- Idempotencia: evita procesar un mismo mensaje de RabbitMQ dos veces
-- =====================================================================
CREATE TABLE IF NOT EXISTS inventario.mensajes_procesados (
    message_id UUID PRIMARY KEY,
    fecha_utc  TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- =====================================================================
-- 7) Datos iniciales: al menos 5 productos con stock (requisito del examen)
-- =====================================================================
INSERT INTO inventario.productos (producto_id, nombre, precio, stock_disponible)
VALUES
    ('P001', 'Teclado mecánico',     45000.00, 10),
    ('P002', 'Mouse inalámbrico',    18000.00, 20),
    ('P003', 'Monitor 24"',         210000.00,  5),
    ('P004', 'Auriculares',          32000.00,  8),
    ('P005', 'Notebook',            950000.00,  2)
ON CONFLICT (producto_id) DO NOTHING;
