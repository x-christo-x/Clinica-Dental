---
id: calidad-codigo
name: Calidad de Código y Revisión
description: Flujo de desarrollo planificar → implementar → revisar → verificar → recordar, inspirado en ECC y wshobson/agents, adaptado a ClínicaDental.
---

# Skill: Calidad de Código y Revisión

## Flujo recomendado (inspirado en ECC)
```
plan → implementar → revisar → verificar → recordar
```

### 1. Planificar antes de construir
- Definir qué entidades de `Models/Entities/` se ven afectadas.
- Identificar qué controladores y acciones se necesitan.
- Determinar si se requiere migración de EF Core.
- Anotar reglas de negocio del dominio dental aplicables (usar la skill `dominio-dental`).

### 2. Implementar con buenas prácticas .NET
- Seguir la skill `dotnet-aspnet-core-mvc` para controladores, vistas y EF Core.
- Seguir la skill `clinica-dental` para estructura y convenciones.
- Escribir nombres claros, en español para mensajes de UI, en inglés/PascalCase para código C#.
- Validar entrada del usuario con Data Annotations y `ModelState.IsValid`.
- Manejar excepciones con `try/catch` y logging; no dejar bloques `catch` vacíos.

### 3. Revisar el código (Code Review)
Antes de considerar una tarea terminada, verificar:
- [ ] ¿Compila sin errores (`dotnet build`)?
- [ ] ¿Se ejecutó la aplicación (`dotnet run`) y se probó el flujo completo?
- [ ] ¿Las consultas a la base de datos son eficientes (`AsNoTracking` donde corresponda)?
- [ ] ¿Se protegieron los datos sensibles de pacientes (no en logs, no en URLs expuestas)?
- [ ] ¿Se usó `[ValidateAntiForgeryToken]` en formularios POST?
- [ ] ¿Los nombres de controladores, acciones y vistas siguen la convención del proyecto?
- [ ] ¿Se respetaron las reglas de negocio del dominio dental (no solapamiento de citas, cédula única, estados permitidos)?

### 4. Verificar
- Ejecutar la aplicación y probar el camino feliz y los caminos de error.
- Verificar migraciones: `dotnet ef migrations list` y `dotnet ef database update` si aplica.
- Probar casos borde: cita en horario ocupado, paciente con cédula duplicada, tratamiento sin odontólogo.

### 5. Recordar y mejorar
- Si descubres un patrón útil o una convención nueva, actualiza esta skill o la skill `clinica-dental`.
- Registra decisiones de arquitectura importantes (qué entidad se eligió, por qué una regla de negocio) en un archivo simple tipo ADR dentro del proyecto si el equipo lo decide.
- Eliminar código muerto o duplicado (refactorizar) cuando notes repetición.

## Seguridad aplicada a datos de salud (OWASP adaptado)
- Validar toda entrada que provenga del usuario.
- Usar anti-forgery tokens en formularios.
- Evitar Inyección SQL: siempre usar EF Core con LINQ, nunca concatenar strings en consultas.
- Proteger controles de acceso: solo personal autorizado debe ver historia clínica y pagos.
- No registrar contraseñas, números de cédula completos ni diagnósticos en logs sin máscara.

## Cómo invocar esta skill
Úsala al iniciar una nueva funcionalidad, antes de marcar una tarea como terminada, o cuando necesites una lista de verificación de calidad y seguridad para código .NET en el contexto de una clínica dental.