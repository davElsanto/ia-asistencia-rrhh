PRAGMA journal_mode = WAL;
PRAGMA foreign_keys = ON;

-- ─────────────────────────────────────────────
-- Tabla: Usuarios
-- ─────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS Usuarios (
    id               INTEGER  PRIMARY KEY AUTOINCREMENT,
    numero_empleado  TEXT     NOT NULL UNIQUE,
    nombre           TEXT     NOT NULL,
    apellido         TEXT     NOT NULL,
    email            TEXT     UNIQUE,
    activo           INTEGER  NOT NULL DEFAULT 1 CHECK (activo IN (0, 1)),
    creado_en        DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- ─────────────────────────────────────────────
-- Tabla: Marcaciones
-- Tipo: entrada | salida | inicio_descanso | fin_descanso
-- ─────────────────────────────────────────────
CREATE TABLE IF NOT EXISTS Marcaciones (
    id          INTEGER  PRIMARY KEY AUTOINCREMENT,
    usuario_id  INTEGER  NOT NULL,
    fecha       DATE     NOT NULL,
    tipo        TEXT     NOT NULL CHECK (tipo IN ('entrada', 'salida', 'inicio_descanso', 'fin_descanso')),
    hora        TIME     NOT NULL,
    creado_en   DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

    FOREIGN KEY (usuario_id) REFERENCES Usuarios(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_marcaciones_usuario_fecha
    ON Marcaciones (usuario_id, fecha);
