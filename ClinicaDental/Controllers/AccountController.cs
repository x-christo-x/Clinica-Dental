using System.Security.Claims;
using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ClinicaDental.Controllers;

public class AccountController : Controller
{
    private readonly ClinicaDbContext _context;
    private readonly SupabaseAuthService _auth;
    private readonly ILogger<AccountController> _logger;

    public AccountController(ClinicaDbContext context, SupabaseAuthService auth, ILogger<AccountController> logger)
    {
        _context = context;
        _auth = auth;
        _logger = logger;
    }

    [AllowAnonymous, HttpGet, EnableRateLimiting("public-auth")]
    public IActionResult Login(string? returnUrl = null) { ViewBag.ReturnUrl = returnUrl; return View(); }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("public-auth")]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return View(model);
        try
        {
            var result = await _auth.SignInAsync(model.Email.Trim(), model.Password, HttpContext.RequestAborted);
            var user = await _context.usuarios.Include(u => u.rol_navigation)
                .SingleOrDefaultAsync(u => u.auth_id == result.AuthId && u.activo, HttpContext.RequestAborted);
            if (user?.rol_navigation == null)
            {
                ModelState.AddModelError(string.Empty, "La cuenta no tiene un perfil activo en la clínica. Contacte a recepción.");
                return View(model);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.auth_id!.Value.ToString()),
                new(ClaimTypes.Name, user.username),
                new(ClaimTypes.Email, user.email),
                new(ClaimTypes.Role, user.rol_navigation.nombre)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = model.RememberMe });

            if (user.rol_navigation.nombre == "Paciente") return RedirectToAction("Index", "PacientePortal");
            if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
            return RedirectToAction("Dashboard", "Home");
        }
        catch (SupabaseAuthException ex)
        {
            _logger.LogInformation("Inicio de sesión rechazado por Supabase (HTTP {StatusCode}).", ex.StatusCode);
            ModelState.AddModelError(string.Empty, ex.StatusCode == 400 || ex.StatusCode == 401
                ? "Correo o contraseña incorrectos. Si acaba de registrarse, confirme primero su correo electrónico."
                : "No se pudo conectar con el servicio de acceso. Inténtelo de nuevo.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo iniciar sesión.");
            ModelState.AddModelError(string.Empty, "No se pudo completar el acceso. Inténtelo de nuevo más tarde.");
        }
        return View(model);
    }

    [AllowAnonymous, HttpGet, EnableRateLimiting("public-auth")]
    public IActionResult Register()
    {
        ViewBag.IsMinor = false;
        return View(new RegisterViewModel { FechaNacimiento = DateTime.Today.AddYears(-30) });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("public-auth")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        model.Email = (model.Email ?? string.Empty).Trim();
        model.Nombres = (model.Nombres ?? string.Empty).Trim();
        model.Apellidos = (model.Apellidos ?? string.Empty).Trim();
        model.Documento = (model.Documento ?? string.Empty).Trim();
        var isMinor = model.FechaNacimiento != default && CalculateAge(model.FechaNacimiento.Date) < 18;
        ViewBag.IsMinor = isMinor;
        if (model.FechaNacimiento == default || model.FechaNacimiento.Date > DateTime.Today)
            ModelState.AddModelError(nameof(model.FechaNacimiento), "La fecha de nacimiento no puede ser futura.");
        if (isMinor)
        {
            model.TutorNombres = model.TutorNombres?.Trim();
            model.TutorApellidos = model.TutorApellidos?.Trim();
            model.TutorDocumento = model.TutorDocumento?.Trim();
            model.TutorTelefono = model.TutorTelefono?.Trim();
            if (string.IsNullOrWhiteSpace(model.TutorNombres)) ModelState.AddModelError(nameof(model.TutorNombres), "Indica quién es la persona responsable.");
            if (string.IsNullOrWhiteSpace(model.TutorApellidos)) ModelState.AddModelError(nameof(model.TutorApellidos), "Indica los apellidos del padre, madre o tutor.");
            if (string.IsNullOrWhiteSpace(model.TutorDocumento)) ModelState.AddModelError(nameof(model.TutorDocumento), "Indica el documento del padre, madre o tutor.");
            if (string.IsNullOrWhiteSpace(model.TutorTelefono)) ModelState.AddModelError(nameof(model.TutorTelefono), "Indica un teléfono de contacto del tutor.");
            if (model.ParentescoTutor is not ("Padre" or "Madre" or "Tutor Legal" or "Otro")) ModelState.AddModelError(nameof(model.ParentescoTutor), "Selecciona el parentesco del tutor.");
            if (!model.ConsentimientoTutor) ModelState.AddModelError(nameof(model.ConsentimientoTutor), "El tutor debe autorizar el registro del menor.");
        }
        if (model.Email.Length > 0 && await _context.usuarios.AnyAsync(u => u.email.ToLower() == model.Email.ToLower()))
            ModelState.AddModelError(nameof(model.Email), "Ya existe una cuenta con ese correo.");
        if (model.Documento.Length > 0 && await _context.pacientes.AnyAsync(p => p.documento == model.Documento))
            ModelState.AddModelError(nameof(model.Documento), "Ya existe un paciente con ese documento.");
        if (!ModelState.IsValid) return View(model);

        try
        {
            var patientRole = await _context.roles.FirstOrDefaultAsync(r => r.nombre.ToLower() == "paciente");
            if (patientRole == null)
            {
                ModelState.AddModelError(string.Empty, "No está configurado el rol Paciente en la base de datos.");
                return View(model);
            }
            AuthResult authUser;
            try
            {
                authUser = await _auth.SignUpAsync(model.Email, model.Password, HttpContext.RequestAborted);
            }
            catch (SupabaseAuthException signupError) when (
                signupError.StatusCode == 409 || signupError.StatusCode == 429 ||
                signupError.Message.Contains("already registered", StringComparison.OrdinalIgnoreCase))
            {
                // A previous signup may have created the Auth account before the
                // application profile was saved. Link it only after password login succeeds.
                try
                {
                    authUser = await _auth.SignInAsync(model.Email, model.Password, HttpContext.RequestAborted);
                }
                catch (SupabaseAuthException signInError)
                {
                    ModelState.AddModelError(string.Empty, signupError.StatusCode == 429
                        ? "El servicio de correo limitó temporalmente los intentos. Si ya recibiste el código, confirma tu correo; si no, espera unos minutos e inténtalo de nuevo."
                        : "Este correo ya tiene una cuenta. Inicia sesión o confirma el correo antes de volver a registrarte.");
                    return View(model);
                }
            }
            var username = await CreateUniqueUsername(model.Email);
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(HttpContext.RequestAborted);
                var user = new usuario
                {
                    auth_id = authUser.AuthId,
                    id_rol = patientRole.id_rol,
                    username = username,
                    email = model.Email,
                    activo = true,
                    creado_en = DateTime.UtcNow
                };
                _context.usuarios.Add(user);
                await _context.SaveChangesAsync(HttpContext.RequestAborted);
                var patient = new paciente
                {
                    id_usuario = user.id_usuario,
                    nombres = model.Nombres,
                    apellidos = model.Apellidos,
                    documento = model.Documento,
                    // The database column is timestamptz; HTML date inputs bind as Unspecified.
                    fecha_nacimiento = DateTime.SpecifyKind(model.FechaNacimiento.Date, DateTimeKind.Utc),
                    telefono = string.IsNullOrWhiteSpace(model.Telefono) ? null : model.Telefono.Trim(),
                    email = model.Email,
                    es_menor = model.FechaNacimiento.Date > DateTime.Today.AddYears(-18),
                    creado_en = DateTime.UtcNow
                };
                _context.pacientes.Add(patient);
                await _context.SaveChangesAsync(HttpContext.RequestAborted);
                if (isMinor)
                {
                    var guardian = await _context.responsables.FirstOrDefaultAsync(r => r.documento == model.TutorDocumento, HttpContext.RequestAborted);
                    if (guardian == null)
                    {
                        guardian = new responsable
                        {
                            id_usuario = user.id_usuario, nombres = model.TutorNombres!, apellidos = model.TutorApellidos!,
                            documento = model.TutorDocumento!, telefono = model.TutorTelefono!, email = model.Email
                        };
                        _context.responsables.Add(guardian);
                        await _context.SaveChangesAsync(HttpContext.RequestAborted);
                    }
                    _context.paciente_responsables.Add(new paciente_responsable
                    {
                        id_paciente = patient.id_paciente, id_responsable = guardian.id_responsable,
                        parentesco = model.ParentescoTutor!, consentimiento_firmado = true, es_principal = true
                    });
                    await _context.SaveChangesAsync(HttpContext.RequestAborted);
                }
                else if (!string.IsNullOrWhiteSpace(patient.telefono))
                {
                    var guardian = await _context.responsables.FirstOrDefaultAsync(r => r.documento == patient.documento, HttpContext.RequestAborted);
                    if (guardian == null)
                    {
                        guardian = new responsable
                        {
                            id_usuario = user.id_usuario, nombres = patient.nombres, apellidos = patient.apellidos,
                            documento = patient.documento, telefono = patient.telefono, email = model.Email
                        };
                        _context.responsables.Add(guardian);
                        await _context.SaveChangesAsync(HttpContext.RequestAborted);
                    }
                    else if (guardian.id_usuario == null)
                    {
                        guardian.id_usuario = user.id_usuario;
                        await _context.SaveChangesAsync(HttpContext.RequestAborted);
                    }
                }
                _context.historias_clinicas.Add(new historia_clinica { id_paciente = patient.id_paciente, activo = true, creado_en = DateTime.UtcNow });
                await _context.SaveChangesAsync(HttpContext.RequestAborted);
                await transaction.CommitAsync(HttpContext.RequestAborted);
            });
            if (!authUser.HasSession)
            {
                TempData["Success"] = "Cuenta creada. Escribe el código de 6 dígitos que enviamos a tu correo.";
                return RedirectToAction(nameof(VerifyEmail), new { email = model.Email });
            }
            TempData["Success"] = "Tu cuenta de paciente está lista. Ya puedes iniciar sesión.";
            return RedirectToAction(nameof(Login));
        }
        catch (SupabaseAuthException ex)
        {
            _logger.LogInformation("Registro rechazado por Supabase Auth (HTTP {StatusCode}).", ex.StatusCode);
            ModelState.AddModelError(string.Empty, ex.StatusCode == 409
                ? ex.Message
                : ex.StatusCode == 422 || ex.StatusCode == 400
                ? "No se pudo crear la cuenta. Comprueba que el correo no esté registrado y que la contraseña tenga al menos 8 caracteres."
                : "No se pudo conectar con el servicio de registro. Inténtelo de nuevo.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo completar el registro del paciente para {Email}.", model.Email);
            ModelState.AddModelError(string.Empty, "No se pudo guardar el perfil de paciente. Revise los datos o contacte a recepción.");
        }
        return View(model);
    }

    [AllowAnonymous, HttpGet, EnableRateLimiting("public-auth")]
    public IActionResult VerifyEmail(string? email) => View(new VerifyOtpViewModel { Email = email?.Trim() ?? string.Empty });

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("public-auth")]
    public async Task<IActionResult> VerifyEmail(VerifyOtpViewModel model)
    {
        model.Email = (model.Email ?? string.Empty).Trim();
        if (!ModelState.IsValid) return View(model);
        try
        {
            var result = await _auth.VerifyOtpAsync(model.Email, model.Code.Trim(), "signup", HttpContext.RequestAborted);
            var user = await FindActiveUserAsync(result.AuthId);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "El correo quedó confirmado, pero no encontramos su ficha clínica. Vuelve a registrarte con el mismo correo y contraseña o contacta a recepción.");
                return View(model);
            }
            await SignInLocalUserAsync(user, persistent: false);
            TempData["Success"] = "Correo confirmado. Ya puedes usar tu portal de paciente.";
            return user.rol_navigation!.nombre == "Paciente"
                ? RedirectToAction("Index", "PacientePortal")
                : RedirectToAction("Dashboard", "Home");
        }
        catch (SupabaseAuthException ex)
        {
            _logger.LogInformation("Verificación de correo rechazada por Supabase (HTTP {StatusCode}).", ex.StatusCode);
            ModelState.AddModelError(nameof(model.Code), "El código es incorrecto o venció. Solicita uno nuevo y vuelve a intentarlo.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo confirmar el correo {Email}.", model.Email);
            ModelState.AddModelError(string.Empty, "No se pudo confirmar el correo en este momento. Inténtalo de nuevo.");
        }
        return View(model);
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("public-auth")]
    public async Task<IActionResult> ResendEmailCode(string email)
    {
        var normalizedEmail = (email ?? string.Empty).Trim();
        if (!System.Net.Mail.MailAddress.TryCreate(normalizedEmail, out _))
        {
            TempData["Error"] = "Escribe un correo válido para solicitar otro código.";
            return RedirectToAction(nameof(VerifyEmail));
        }
        try
        {
            await _auth.ResendSignupOtpAsync(normalizedEmail, HttpContext.RequestAborted);
            TempData["Success"] = "Si la cuenta necesita confirmación, enviaremos un nuevo código. Revisa también la carpeta de correo no deseado.";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo reenviar el código de registro.");
            TempData["Error"] = "No se pudo enviar el código. Espera un minuto y vuelve a intentarlo.";
        }
        return RedirectToAction(nameof(VerifyEmail), new { email = normalizedEmail });
    }

    [AllowAnonymous, HttpGet, EnableRateLimiting("public-auth")]
    public IActionResult ForgotPassword() => View(new RequestPasswordResetViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("public-auth")]
    public async Task<IActionResult> ForgotPassword(RequestPasswordResetViewModel model)
    {
        model.Email = (model.Email ?? string.Empty).Trim();
        if (!ModelState.IsValid) return View(model);
        try
        {
            await _auth.RequestPasswordResetAsync(model.Email, HttpContext.RequestAborted);
            TempData["Success"] = "Si el correo está registrado, recibirás un código para cambiar la contraseña. Revisa también el correo no deseado.";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo solicitar recuperación de contraseña.");
            TempData["Error"] = "No pudimos solicitar el código ahora. Inténtalo de nuevo más tarde.";
        }
        return RedirectToAction(nameof(ResetPassword), new { email = model.Email });
    }

    [AllowAnonymous, HttpGet, EnableRateLimiting("public-auth")]
    public IActionResult ResetPassword(string? email) => View(new ResetPasswordViewModel { Email = email?.Trim() ?? string.Empty });

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("public-auth")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        model.Email = (model.Email ?? string.Empty).Trim();
        if (!ModelState.IsValid) return View(model);
        try
        {
            var verified = await _auth.VerifyOtpAsync(model.Email, model.Code.Trim(), "recovery", HttpContext.RequestAborted);
            if (string.IsNullOrWhiteSpace(verified.AccessToken))
            {
                ModelState.AddModelError(nameof(model.Code), "No se pudo validar el código de recuperación. Solicita uno nuevo.");
                return View(model);
            }
            await _auth.UpdatePasswordAsync(verified.AccessToken, model.NewPassword, HttpContext.RequestAborted);
            TempData["Success"] = "Contraseña actualizada. Ya puedes iniciar sesión con tu nueva contraseña.";
            return RedirectToAction(nameof(Login));
        }
        catch (SupabaseAuthException ex)
        {
            _logger.LogInformation("Recuperación de contraseña rechazada por Supabase (HTTP {StatusCode}).", ex.StatusCode);
            ModelState.AddModelError(string.Empty, "El código es inválido o venció. Solicita uno nuevo e inténtalo otra vez.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo actualizar la contraseña de {Email}.", model.Email);
            ModelState.AddModelError(string.Empty, "No se pudo cambiar la contraseña en este momento. Inténtalo de nuevo.");
        }
        return View(model);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private async Task<usuario?> FindActiveUserAsync(Guid authId) =>
        await _context.usuarios.Include(u => u.rol_navigation)
            .SingleOrDefaultAsync(u => u.auth_id == authId && u.activo, HttpContext.RequestAborted);

    private async Task SignInLocalUserAsync(usuario user, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.auth_id!.Value.ToString()),
            new(ClaimTypes.Name, user.username),
            new(ClaimTypes.Email, user.email),
            new(ClaimTypes.Role, user.rol_navigation?.nombre ?? string.Empty)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = persistent });
    }

    private static int CalculateAge(DateTime birthDate)
    {
        var today = ClinicTime.Now.Date;
        var age = today.Year - birthDate.Year;
        if (birthDate.Date > today.AddYears(-age)) age--;
        return age;
    }

    private async Task<string> CreateUniqueUsername(string email)
    {
        var root = email.Split('@')[0].ToLowerInvariant();
        var safe = new string(root.Where(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-').Take(45).ToArray());
        if (string.IsNullOrWhiteSpace(safe)) safe = "paciente";
        var candidate = safe;
        for (var suffix = 1; await _context.usuarios.AnyAsync(u => u.username == candidate); suffix++)
            candidate = $"{safe[..Math.Min(safe.Length, 50)]}{suffix}";
        return candidate;
    }
}
