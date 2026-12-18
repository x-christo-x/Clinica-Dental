using System.ComponentModel.DataAnnotations;

namespace ClinicaDental.Models;

public sealed class LoginViewModel
{
    [Required, EmailAddress, Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;
    [Required, DataType(DataType.Password), Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; }
}

public sealed class RegisterViewModel
{
    [Required, StringLength(100), Display(Name = "Nombres")]
    public string Nombres { get; set; } = string.Empty;
    [Required, StringLength(100), Display(Name = "Apellidos")]
    public string Apellidos { get; set; } = string.Empty;
    [Required, StringLength(30), Display(Name = "Documento de identidad")]
    public string Documento { get; set; } = string.Empty;
    [Required, DataType(DataType.Date), Display(Name = "Fecha de nacimiento")]
    public DateTime FechaNacimiento { get; set; }
    [Phone, StringLength(30), Display(Name = "Teléfono (opcional)")]
    public string? Telefono { get; set; }
    [Required, EmailAddress, StringLength(120), Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;
    [Required, MinLength(8), DataType(DataType.Password), Display(Name = "Contraseña (mínimo 8 caracteres)")]
    public string Password { get; set; } = string.Empty;
    [Required, Compare(nameof(Password)), DataType(DataType.Password), Display(Name = "Repetir contraseña")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public string? ParentescoTutor { get; set; }
    public string? TutorNombres { get; set; }
    public string? TutorApellidos { get; set; }
    public string? TutorDocumento { get; set; }
    public string? TutorTelefono { get; set; }
    public bool ConsentimientoTutor { get; set; }
}

public sealed class VerifyOtpViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
    [Required, RegularExpression("^[0-9]{6}$", ErrorMessage = "Escribe los 6 dígitos del código.")]
    public string Code { get; set; } = string.Empty;
}

public sealed class RequestPasswordResetViewModel
{
    [Required, EmailAddress, Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;
}

public sealed class ResetPasswordViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
    [Required, RegularExpression("^[0-9]{6}$", ErrorMessage = "Escribe los 6 dígitos del código.")]
    public string Code { get; set; } = string.Empty;
    [Required, MinLength(8), DataType(DataType.Password), Display(Name = "Nueva contraseña")]
    public string NewPassword { get; set; } = string.Empty;
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password), Display(Name = "Confirmar contraseña")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class PatientFileViewModel
{
    public int IdArchivo { get; init; }
    public int IdPaciente { get; init; }
    public string Nombre { get; init; } = string.Empty;
    public string Categoria { get; init; } = string.Empty;
    public string TipoMime { get; init; } = string.Empty;
    public long TamanoBytes { get; init; }
    public DateTime CreadoEn { get; init; }
    public string UrlFirmada { get; init; } = string.Empty;
}

public sealed class PatientPortalViewModel
{
    public List<PortalPatientViewModel> Patients { get; init; } = [];
}

public sealed class PortalPatientViewModel
{
    public Entities.paciente Patient { get; init; } = new();
    public List<Entities.paciente_responsable> Guardians { get; init; } = [];
    public List<Entities.cita> Appointments { get; init; } = [];
    public List<PatientFileViewModel> Files { get; init; } = [];
    public List<Entities.odontograma_registro> Odontogram { get; init; } = [];
    public int Age { get; init; }
    public bool IsMinor => Age < 18;
}

public sealed class PatientAppointmentRequestViewModel
{
    [Required, Display(Name = "Paciente")]
    public int PatientId { get; set; }
    [Required, Display(Name = "Odontólogo")]
    public int DentistId { get; set; }
    [Required, Display(Name = "Servicio")]
    public int ServiceId { get; set; }
    [Required, Display(Name = "Fecha y hora preferida")]
    public DateTime PreferredStart { get; set; }
    public IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Patients { get; set; } = [];
    public IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Dentists { get; set; } = [];
    public IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Services { get; set; } = [];
}

public sealed class AddDependentViewModel
{
    [Required, StringLength(100), Display(Name = "Nombres del menor")]
    public string Nombres { get; set; } = string.Empty;
    [Required, StringLength(100), Display(Name = "Apellidos del menor")]
    public string Apellidos { get; set; } = string.Empty;
    [Required, StringLength(30), Display(Name = "Documento del menor")]
    public string Documento { get; set; } = string.Empty;
    [Required, DataType(DataType.Date), Display(Name = "Fecha de nacimiento")]
    public DateTime FechaNacimiento { get; set; }
    [StringLength(30), Phone, Display(Name = "Teléfono (opcional)")]
    public string? Telefono { get; set; }
    [StringLength(200), Display(Name = "Dirección (opcional)")]
    public string? Direccion { get; set; }
    [Required, Display(Name = "Parentesco")]
    public string Parentesco { get; set; } = string.Empty;
    public bool Consentimiento { get; set; }
    public string? ResponsableNombres { get; set; }
    public string? ResponsableApellidos { get; set; }
    public string? ResponsableDocumento { get; set; }
    public string? ResponsableTelefono { get; set; }
}

public sealed record CalendarDay(DateTime Date, bool IsCurrentMonth, bool IsToday, bool IsSelected, int AppointmentCount);

public sealed class AppointmentCalendarViewModel
{
    public DateTime Month { get; init; }
    public DateTime SelectedDate { get; init; }
    public List<CalendarDay> Days { get; init; } = [];
    public List<Entities.cita> SelectedAppointments { get; init; } = [];
    public IReadOnlyList<string> States { get; init; } = [];
    public string? StateFilter { get; init; }
    public string MonthLabel => Month.ToString("MMMM yyyy", new System.Globalization.CultureInfo("es-ES"));
}
