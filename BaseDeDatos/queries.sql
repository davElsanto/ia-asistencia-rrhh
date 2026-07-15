-- ─────────────────────────────────────────────
-- Consultas de referencia para el asistente
-- ─────────────────────────────────────────────

-- 1. Marcaciones de un usuario en una fecha específica
SELECT tipo, hora
FROM   Marcaciones
WHERE  usuario_id = 1
  AND  fecha = '2026-07-14'
ORDER  BY hora;

-- 2. Marcaciones de la semana actual de un usuario
SELECT fecha, tipo, hora
FROM   Marcaciones
WHERE  usuario_id = 1
  AND  fecha BETWEEN date('now', 'weekday 1', '-7 days') AND date('now')
ORDER  BY fecha, hora;

-- 3. Horas trabajadas por día (excluye descanso)
SELECT
    fecha,
    MAX(CASE WHEN tipo = 'entrada'  THEN hora END) AS entrada,
    MAX(CASE WHEN tipo = 'salida'   THEN hora END) AS salida,
    MAX(CASE WHEN tipo = 'inicio_descanso' THEN hora END) AS inicio_descanso,
    MAX(CASE WHEN tipo = 'fin_descanso'    THEN hora END) AS fin_descanso,
    ROUND(
        (strftime('%s', MAX(CASE WHEN tipo = 'salida' THEN hora END))
       - strftime('%s', MAX(CASE WHEN tipo = 'entrada' THEN hora END))
       - COALESCE(
             strftime('%s', MAX(CASE WHEN tipo = 'fin_descanso' THEN hora END))
           - strftime('%s', MAX(CASE WHEN tipo = 'inicio_descanso' THEN hora END)),
             0)
        ) / 3600.0, 2
    ) AS horas_trabajadas
FROM   Marcaciones
WHERE  usuario_id = 1
GROUP  BY fecha
ORDER  BY fecha;

-- 4. Buscar usuario por número de empleado
SELECT id, nombre, apellido, email
FROM   Usuarios
WHERE  numero_empleado = 'EMP001'
  AND  activo = 1;
