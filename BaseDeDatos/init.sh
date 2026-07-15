#!/usr/bin/env bash
# Crea o reinicia la base de datos SQLite
set -e

DB="asistencia_rrhh.db"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

if [ -f "$SCRIPT_DIR/$DB" ]; then
  echo "Eliminando base de datos existente..."
  rm "$SCRIPT_DIR/$DB"
fi

echo "Creando esquema..."
sqlite3 "$SCRIPT_DIR/$DB" < "$SCRIPT_DIR/schema.sql"

echo "Insertando datos de prueba..."
sqlite3 "$SCRIPT_DIR/$DB" < "$SCRIPT_DIR/seed.sql"

echo "Base de datos lista: $SCRIPT_DIR/$DB"
