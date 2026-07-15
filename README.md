# IA Asistencia RRHH

Asistente de Recursos Humanos que permite consultar marcaciones, asistencias y horarios del equipo usando **lenguaje natural**. El usuario escribe preguntas en español y el sistema genera SQL automáticamente, lo ejecuta contra la base de datos y devuelve una respuesta formateada.

## Arquitectura

```
Frontend (Angular) → Backend (.NET 9) → Proveedor IA → SQL → SQLite → Respuesta en markdown
```

**Flujo de una consulta:**
1. El usuario escribe una pregunta en el chat
2. El backend envía la pregunta al proveedor IA configurado para generar SQL (few-shot prompting)
3. Se ejecuta el SQL en modo solo lectura contra SQLite
4. Los resultados se envían de vuelta al proveedor IA para generar una respuesta en lenguaje natural con markdown
5. La respuesta se transmite al frontend via SSE (streaming)

## Estructura del proyecto

```
ia-asistencia-rrhh/
├── backend/               .NET 9 Minimal API
│   ├── Ai/
│   │   ├── IAiProvider.cs         Interfaz común para todos los proveedores
│   │   ├── OllamaProvider.cs      LLM local (Ollama)
│   │   ├── ClaudeProvider.cs      Anthropic Claude API
│   │   ├── GeminiProvider.cs      Google Gemini API
│   │   └── GroqProvider.cs        Groq API (OpenAI-compatible)
│   ├── Database/
│   │   ├── DbInitializer.cs       Crea e inicializa la base al arrancar
│   │   ├── MarcacionesRepository.cs  Ejecuta SELECT en modo read-only
│   │   └── SystemPrompts.cs       Prompts few-shot para SQL y respuestas
│   ├── Program.cs                 Entry point, rutas y DI
│   └── appsettings.json           Configuración de proveedores IA
├── frontend/              Angular 21 (standalone components + signals)
│   └── src/app/
│       ├── chat/                  Componente principal del chat
│       ├── services/chat.service.ts  Consumo SSE con fetch API
│       └── pipes/markdown.pipe.ts    Renderizado de markdown con marked
└── BaseDeDatos/
    ├── schema.sql                 Definición de tablas
    ├── seed.sql                   Datos de prueba (6 empleados, 2 meses)
    └── asistencia_rrhh.db         Base SQLite (generada automáticamente)
```

## Base de datos

```sql
Usuarios(id, numero_empleado, nombre, apellido, email, activo)
Marcaciones(id, usuario_id, fecha, tipo, hora)
-- tipo: 'entrada' | 'salida' | 'inicio_descanso' | 'fin_descanso'
```

La base se crea automáticamente al iniciar el backend si no existe.

## Proveedores IA soportados

El proveedor se configura en `appsettings.json` cambiando `Ai:Provider`:

| Provider | Valor | Notas |
|----------|-------|-------|
| Ollama (local) | `"Ollama"` | Requiere Ollama corriendo en `localhost:11434` |
| Anthropic Claude | `"Claude"` | Requiere API key con créditos |
| Google Gemini | `"Gemini"` | Free tier: 1,500 req/día, sin tarjeta |
| Groq | `"Groq"` | Free tier: 14,400 req/día, sin tarjeta |

```json
"Ai": {
  "Provider": "Groq",
  "Ollama": { "BaseUrl": "http://localhost:11434", "Model": "llama3" },
  "Claude": { "ApiKey": "", "Model": "claude-sonnet-4-6" },
  "Gemini": { "ApiKey": "", "Model": "gemini-2.0-flash" },
  "Groq":   { "ApiKey": "", "Model": "llama-3.3-70b-versatile" }
}
```

## Requisitos

- .NET 9 SDK
- Node.js 20+ / Angular CLI
- (Opcional) Ollama con modelo `llama3` para uso local

## Cómo correr

```bash
# Backend
cd backend
dotnet run

# Frontend
cd frontend
ng serve
```

- Backend: `http://localhost:5105`
- Frontend: `http://localhost:4200`

## Ejemplos de consultas

- ¿Quién llegó tarde hoy?
- Muestra las marcaciones de esta semana
- ¿Quién no registró salida ayer?
- ¿Cuántas horas trabajó cada empleado este mes?
- Muestra los empleados con más tardanzas en junio
