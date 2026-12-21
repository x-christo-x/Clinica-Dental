using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClinicaDental.Services;

public sealed class AppointmentNotificationQueue(ClinicaDbContext db)
{
    public async Task EnqueueAsync(cita appointment, string eventType)
    {
        var patient = await db.pacientes.AsNoTracking().FirstOrDefaultAsync(p => p.id_paciente == appointment.id_paciente);
        if (patient == null) return;
        var guardian = await db.paciente_responsables.AsNoTracking()
            .Where(r => r.id_paciente == patient.id_paciente && r.responsable_navigation != null)
            .OrderByDescending(r => r.id_responsable == appointment.id_responsable_reserva)
            .ThenByDescending(r => r.es_principal)
            .Select(r => r.responsable_navigation).FirstOrDefaultAsync();
        var minor = AppointmentEligibility.IsMinor(patient.fecha_nacimiento, ClinicTime.FromUtc(appointment.fecha_hora_inicio).Date);
        var email = minor ? guardian?.email : patient.email;
        var phone = minor ? guardian?.telefono : patient.telefono;

        async Task AddAsync(string channel, string? recipient)
        {
            if (string.IsNullOrWhiteSpace(recipient)) return;
            var id = appointment.id_cita;
            if (db.recordatorios_cita.Local.Any(r => r.id_cita == id && r.canal == channel && r.tipo_evento == eventType) ||
                await db.recordatorios_cita.AnyAsync(r => r.id_cita == id && r.canal == channel && r.tipo_evento == eventType)) return;
            db.recordatorios_cita.Add(new recordatorio_cita
            {
                id_cita = id, canal = channel, destinatario = recipient.Trim(), tipo_evento = eventType,
                programado_para = DateTime.UtcNow, estado = "PENDIENTE"
            });
        }

        await AddAsync("EMAIL", email);
        if (patient.notificaciones_whatsapp) await AddAsync("WHATSAPP", NormalizePhone(phone));
    }

    public async Task StateChangedAsync(cita appointment, string previous)
    {
        if (previous == appointment.estado) return;
        if (appointment.estado is "CONFIRMADA" or "CANCELADA")
            await EnqueueAsync(appointment, appointment.estado);
        if (appointment.estado == "CANCELADA")
        {
            var pending = await db.recordatorios_cita.Where(r => r.id_cita == appointment.id_cita &&
                r.tipo_evento == "DIA_CITA" && r.estado == "PENDIENTE").ToListAsync();
            foreach (var row in pending) row.estado = "CANCELADO";
        }
    }

    private static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length == 8) digits = "591" + digits;
        return digits.Length is >= 10 and <= 15 ? digits : null;
    }
}

public sealed class AppointmentNotificationWorker(
    IServiceScopeFactory scopes, IConfiguration config, IHttpClientFactory httpFactory,
    ILogger<AppointmentNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunOnceAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "No se pudo procesar la cola de avisos de citas."); }
            try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private bool GmailApiReady => !string.IsNullOrWhiteSpace(config["GMAIL_USER"]) &&
        !string.IsNullOrWhiteSpace(config["GMAIL_CLIENT_ID"]) && !string.IsNullOrWhiteSpace(config["GMAIL_CLIENT_SECRET"]) &&
        !string.IsNullOrWhiteSpace(config["GMAIL_REFRESH_TOKEN"]);
    private bool EmailReady => GmailApiReady ||
        (!string.IsNullOrWhiteSpace(config["GMAIL_USER"]) && !string.IsNullOrWhiteSpace(config["GMAIL_APP_PASSWORD"]));
    private bool WhatsAppReady => !string.IsNullOrWhiteSpace(config["WHATSAPP_TOKEN"]) &&
        !string.IsNullOrWhiteSpace(config["WHATSAPP_PHONE_ID"]) && !string.IsNullOrWhiteSpace(config["WHATSAPP_API_VERSION"]);

    private async Task RunOnceAsync(CancellationToken ct)
    {
        var emailReady = EmailReady;
        var whatsappReady = WhatsAppReady;
        if (!emailReady && !whatsappReady) return;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClinicaDbContext>();
        var queue = scope.ServiceProvider.GetRequiredService<AppointmentNotificationQueue>();
        var now = DateTime.UtcNow;
        var tomorrow = ClinicTime.ToUtc(ClinicTime.Now.Date.AddDays(1));
        var todayAppointments = await db.citas.AsNoTracking().Where(c => c.estado == "CONFIRMADA" &&
            c.fecha_hora_inicio > now && c.fecha_hora_inicio < tomorrow).ToListAsync(ct);
        foreach (var appointment in todayAppointments) await queue.EnqueueAsync(appointment, "DIA_CITA");
        await db.SaveChangesAsync(ct);

        var pending = await db.recordatorios_cita.AsNoTracking()
            .Where(r => r.tipo_evento != null && r.estado == "PENDIENTE" && r.programado_para <= now &&
                ((r.canal == "EMAIL" && emailReady) || (r.canal == "WHATSAPP" && whatsappReady)))
            .OrderBy(r => r.programado_para).Take(50).ToListAsync(ct);
        foreach (var row in pending)
        {
            // A short lease prevents two workers from sending the same pending item concurrently.
            var claimed = await db.recordatorios_cita.Where(r => r.id_recordatorio == row.id_recordatorio &&
                r.estado == "PENDIENTE" && r.programado_para <= now)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.programado_para, now.AddMinutes(5))
                    .SetProperty(r => r.intentos, r => r.intentos + 1), ct);
            if (claimed == 0) continue;
            var appointment = await db.citas.AsNoTracking().Include(c => c.paciente_navigation)
                .FirstOrDefaultAsync(c => c.id_cita == row.id_cita, ct);
            var valid = appointment != null && (row.tipo_evento switch
            {
                "CONFIRMADA" => appointment.estado == "CONFIRMADA",
                "CANCELADA" => appointment.estado == "CANCELADA",
                "DIA_CITA" => appointment.estado == "CONFIRMADA" && appointment.fecha_hora_inicio > DateTime.UtcNow,
                _ => false
            });
            if (!valid)
            {
                await db.recordatorios_cita.Where(r => r.id_recordatorio == row.id_recordatorio)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.estado, "CANCELADO"), ct);
                continue;
            }
            try
            {
                var local = ClinicTime.FromUtc(appointment!.fecha_hora_inicio);
                var name = appointment.paciente_navigation?.nombres.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "paciente";
                var date = local.ToString("dd/MM/yyyy");
                var time = local.ToString("HH:mm");
                var message = row.tipo_evento switch
                {
                    "CONFIRMADA" => $"Hola {name}, tu cita en Más Sonrisa fue confirmada para el {date} a las {time}.",
                    "CANCELADA" => $"Hola {name}, tu cita del {date} a las {time} fue cancelada. Comunícate con recepción para coordinar otra fecha.",
                    _ => $"Hola {name}, te recordamos tu cita de hoy a las {time} en Más Sonrisa."
                };
                if (row.canal == "EMAIL") await SendEmailAsync(row.destinatario, message, ct);
                else await SendWhatsAppAsync(row, name, date, time, ct);
                await db.recordatorios_cita.Where(r => r.id_recordatorio == row.id_recordatorio)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.estado, "ENVIADO")
                        .SetProperty(r => r.enviado_en, DateTime.UtcNow).SetProperty(r => r.ultimo_error, (string?)null), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Falló el envío del aviso {Id} por {Channel} ({ErrorType}).", row.id_recordatorio, row.canal, ex.GetType().Name);
                await db.recordatorios_cita.Where(r => r.id_recordatorio == row.id_recordatorio)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.estado, r => r.intentos >= 5 ? "FALLIDO" : "PENDIENTE")
                        .SetProperty(r => r.ultimo_error, "El proveedor no aceptó el envío.")
                        .SetProperty(r => r.programado_para, DateTime.UtcNow.AddMinutes(5)), ct);
            }
        }
    }

    private async Task SendEmailAsync(string recipient, string message, CancellationToken ct)
    {
        if (GmailApiReady)
        {
            var client = httpFactory.CreateClient();
            using var tokenResponse = await client.PostAsync("https://oauth2.googleapis.com/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = config["GMAIL_CLIENT_ID"]!,
                    ["client_secret"] = config["GMAIL_CLIENT_SECRET"]!,
                    ["refresh_token"] = config["GMAIL_REFRESH_TOKEN"]!,
                    ["grant_type"] = "refresh_token"
                }), ct);
            tokenResponse.EnsureSuccessStatusCode();
            using var tokenJson = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(ct));
            var token = tokenJson.RootElement.GetProperty("access_token").GetString();
            var from = new MailAddress(config["GMAIL_USER"]!).Address;
            var to = new MailAddress(recipient).Address;
            var subject = Convert.ToBase64String(Encoding.UTF8.GetBytes("Aviso de cita · Más Sonrisa"));
            var body = Convert.ToBase64String(Encoding.UTF8.GetBytes(message), Base64FormattingOptions.InsertLineBreaks);
            var mime = $"From: {from}\r\nTo: {to}\r\nSubject: =?utf-8?B?{subject}?=\r\nMIME-Version: 1.0\r\nContent-Type: text/plain; charset=UTF-8\r\nContent-Transfer-Encoding: base64\r\n\r\n{body}";
            var raw = Convert.ToBase64String(Encoding.UTF8.GetBytes(mime)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/messages/send");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = JsonContent.Create(new { raw });
            using var response = await client.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            return;
        }
        using var smtp = new SmtpClient("smtp.gmail.com", 587)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(config["GMAIL_USER"], config["GMAIL_APP_PASSWORD"])
        };
        using var mail = new MailMessage(config["GMAIL_USER"]!, recipient, "Aviso de cita · Más Sonrisa", message);
        await smtp.SendMailAsync(mail, ct);
    }

    private async Task SendWhatsAppAsync(recordatorio_cita row, string name, string date, string time, CancellationToken ct)
    {
        var template = row.tipo_evento switch
        {
            "CONFIRMADA" => config["WHATSAPP_TEMPLATE_CONFIRMED"] ?? "cita_confirmada",
            "CANCELADA" => config["WHATSAPP_TEMPLATE_CANCELLED"] ?? "cita_cancelada",
            _ => config["WHATSAPP_TEMPLATE_TODAY"] ?? "cita_hoy"
        };
        var values = row.tipo_evento == "DIA_CITA" ? new[] { name, time } : new[] { name, date, time };
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://graph.facebook.com/{config["WHATSAPP_API_VERSION"]}/{config["WHATSAPP_PHONE_ID"]}/messages");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["WHATSAPP_TOKEN"]);
        request.Content = JsonContent.Create(new
        {
            messaging_product = "whatsapp", to = row.destinatario, type = "template",
            template = new { name = template, language = new { code = config["WHATSAPP_LANGUAGE"] ?? "es" },
                components = new[] { new { type = "body", parameters = values.Select(v => new { type = "text", text = v }).ToArray() } } }
        });
        using var response = await httpFactory.CreateClient().SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}
