using System.Globalization;
using System.Text;
using ClinicaDental.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicaDental.Services;

public sealed class AppointmentEligibility(ClinicaDbContext db)
{
    public static bool IsMinor(DateTime birthDate, DateTime today)
        => birthDate.Date > today.Date.AddYears(-18);

    public static bool IsPediatric(string? specialty)
    {
        if (string.IsNullOrWhiteSpace(specialty)) return false;
        var normalized = specialty.Normalize(NormalizationForm.FormD);
        var plain = new string(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToUpperInvariant();
        return plain.Contains("ODONTOPEDIATR", StringComparison.Ordinal);
    }

    public async Task<(string? Error, int Minutes)> CheckAsync(int patientId, int dentistId, int serviceId, DateTime startUtc)
    {
        var patient = await db.pacientes.AsNoTracking().FirstOrDefaultAsync(p => p.id_paciente == patientId);
        var dentist = await db.odontologos.AsNoTracking().Include(o => o.especialidad_navigation)
            .FirstOrDefaultAsync(o => o.id_odontologo == dentistId && o.activo);
        var service = await db.servicios.AsNoTracking().FirstOrDefaultAsync(s => s.id_servicio == serviceId && s.activo);
        if (patient == null || dentist == null || service == null) return ("Selecciona un paciente, profesional y servicio válidos.", 0);
        var minor = IsMinor(patient.fecha_nacimiento, ClinicTime.FromUtc(startUtc).Date);
        var pediatric = IsPediatric(dentist.especialidad_navigation?.nombre);
        if (pediatric && !minor)
            return ("Odontopediatría atiende únicamente a pacientes menores de 18 años.", 0);
        if (minor && !pediatric)
            return ("Para este paciente menor de 18 años, selecciona un especialista en Odontopediatría.", 0);

        var assignment = await db.odontologo_servicios.AsNoTracking()
            .FirstOrDefaultAsync(x => x.id_odontologo == dentistId && x.id_servicio == serviceId);
        if (assignment is { habilitado: false } ||
            (assignment == null && await db.odontologo_servicios.AnyAsync(x => x.id_odontologo == dentistId)))
            return ("El profesional no tiene habilitado ese servicio.", 0);

        var minutes = assignment?.duracion_personalizada ?? service.duracion_minutos;
        if (minutes <= 0) minutes = 30;
        var localStart = ClinicTime.FromUtc(startUtc);
        var localEnd = localStart.AddMinutes(minutes);
        var available = await db.horarios.AsNoTracking().AnyAsync(h => h.id_odontologo == dentistId && h.activo &&
            h.dia_semana == (short)localStart.DayOfWeek && h.hora_inicio <= localStart.TimeOfDay &&
            h.hora_fin >= localEnd.TimeOfDay);
        if (localEnd.Date != localStart.Date || !available)
            return ("El horario está fuera de la disponibilidad del profesional.", 0);
        return (null, minutes);
    }
}
