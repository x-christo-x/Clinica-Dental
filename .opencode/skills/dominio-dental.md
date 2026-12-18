---
id: dominio-dental
name: Dominio Clínica Dental
description: Reglas de negocio, entidades y validaciones del dominio odontológico para el proyecto ClínicaDental.
---

# Skill: Dominio Clínica Dental

## Entidades del dominio y su propósito
| Entidad | Archivo | Propósito |
|---------|---------|-----------|
| Paciente | `paciente.cs` | Datos del paciente, información de contacto, cédula. |
| Cita | `cita.cs` | Agenda de citas con fecha, hora, odontólogo y estado. |
| Odontologo | `odontologo.cs` | Profesionales de la clínica, especialidades y horarios. |
| Tratamiento | `tratamiento.cs` | Plan de tratamiento asignado a un paciente. |
| Servicio | `servicio.cs` | Servicios odontológicos (limpieza, empaste, extracción, etc.). |
| Especialidad | `especialidad.cs` | Especialidades de los odontólogos. |
| HistoriaClinica | `historia_clinica.cs` | Registro clínico confidencial por paciente. |
| OdontogramaRegistro | `odontograma_registro.cs` | Estado de las piezas dentales del paciente. |
| Pago | `pago.cs` | Pagos asociados a citas o tratamientos. |
| Consulta | `consulta.cs` | Registros de consulta/atención. |
| RecordatorioCita | `recordatorio_cita.cs` | Recordatorios automáticos de citas próximas. |
| DetalleTratamiento | `detalle_tratamiento.cs` | Servicios que componen un tratamiento. |
| Diagnostico | `diagnostico.cs` | Diagnósticos emitidos en una consulta. |
| BloqueoAgenda | `bloqueo_agenda.cs` | Bloques de tiempo no disponibles en la agenda. |
| Auditoria | `auditoria.cs` | Registro de cambios críticos en el sistema. |

## Reglas de negocio clave
1. **Unicidad del paciente:** la cédula/documento de identidad debe ser única por paciente.
2. **No solapamiento de citas:** un odontólogo no puede tener dos citas en el mismo horario. Validar antes de crear/editar una cita.
3. **Estados de cita:** `Pendiente`, `Confirmada`, `EnCurso`, `Completada`, `Cancelada`, `NoAsistio`. Solo algunas transiciones están permitidas (ej. `Pendiente → Confirmada`, `Confirmada → EnCurso`).
4. **Tratamiento:** debe tener un paciente y un odontólogo asignados. Puede tener uno o más `DetalleTratamiento` (servicios).
5. **Historia clínica:** una por paciente, confidencial, solo accesible por personal autorizado.
6. **Odontograma:** registra el estado de cada pieza dental (sana, cariada, obturada, extraída, etc.).
7. **Pago:** se asocia a una cita o tratamiento, con monto, método y fecha.
8. **Recordatorio:** se dispara antes de la fecha de la cita (configurable, ej. 24 horas).
9. **Auditoría:** registrar quién, cuándo y qué cambió en entidades críticas (pacientes, citas, tratamientos, pagos).

## Validaciones del dominio
- Campos obligatorios: nombre, apellido, cédula, fecha de nacimiento del paciente.
- Fecha de cita no puede ser anterior a hoy (excepto para citas históricas ya registradas).
- Teléfono y email con formato válido cuando se proporcionen.
- No eliminar pacientes que tengan citas o historial clínico asociado (usar soft delete o restricción de integridad).
- Montos de pago mayores a cero.

## Datos sensibles y protección
- Los datos de salud (diagnósticos, tratamientos, odontograma, historia clínica) son información sensible.
- No mostrarlos en pantallas públicas ni enviarlos por correo sin cifrar.
- Registrar accesos a historia clínica en la tabla `Auditoria` cuando se implemente trazabilidad.

## Cómo invocar esta skill
Úsala cuando necesites modelar una regla de negocio del consultorio dental, validar una operación antes de guardarla en la base de datos, o recordar qué entidades intervienen en un flujo clínico (agendar cita, crear tratamiento, registrar pago, etc.).