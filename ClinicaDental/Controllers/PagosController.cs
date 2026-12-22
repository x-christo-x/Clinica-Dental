using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ClinicaDental.Services;
using System.Security.Claims;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;

namespace ClinicaDental.Controllers;

[Authorize(Roles = "Secretaria,Administrador")]
public class PagosController : Controller
{
    private static readonly string[] Metodos = { "EFECTIVO", "QR", "TRANSFERENCIA", "TARJETA" };
    private readonly ClinicaDbContext _context;
    public PagosController(ClinicaDbContext context) => _context = context;

    public async Task<IActionResult> Index()
    {
        var pagos = await _context.pagos.AsNoTracking()
            .Include(p => p.tratamiento_navigation).ThenInclude(t => t!.paciente_navigation)
            .Include(p => p.tratamiento_navigation).ThenInclude(t => t!.cita_navigation)
                .ThenInclude(c => c!.cita_navigation).ThenInclude(c => c!.servicio_navigation)
            .OrderByDescending(p => p.fecha_pago).ToListAsync();
        return View(pagos);
    }

    public async Task<IActionResult> Create(int? tratamientoId)
    {
        var model = new pago { id_tratamiento = tratamientoId ?? 0, fecha_pago = ClinicTime.Now, metodo_pago = "EFECTIVO" };
        await LoadOptions(model.id_tratamiento, model.metodo_pago);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(pago model)
    {
        var treatment = await _context.tratamientos.FirstOrDefaultAsync(t => t.id_tratamiento == model.id_tratamiento);
        if (treatment == null) ModelState.AddModelError(nameof(model.id_tratamiento), "Seleccione un tratamiento válido.");
        if (treatment?.estado == "ANULADO") ModelState.AddModelError(nameof(model.id_tratamiento), "No se pueden registrar pagos para un tratamiento anulado.");
        model.monto = decimal.Round(model.monto, 2, MidpointRounding.AwayFromZero);
        if (model.monto <= 0) ModelState.AddModelError(nameof(model.monto), "El monto debe ser mayor que cero.");
        if (!Metodos.Contains(model.metodo_pago)) ModelState.AddModelError(nameof(model.metodo_pago), "Seleccione un método válido.");
        if (treatment != null)
        {
            var paid = await _context.pagos.Where(p => p.id_tratamiento == treatment.id_tratamiento).SumAsync(p => (decimal?)p.monto) ?? 0m;
            var balance = treatment.total_a_pagar - paid;
            if (balance <= 0) ModelState.AddModelError(nameof(model.id_tratamiento), "El tratamiento ya está pagado por completo.");
            else if (model.monto > balance) ModelState.AddModelError(nameof(model.monto), $"El monto supera el saldo disponible ({balance:N2}).");
            if (ModelState.IsValid)
                treatment.estado = TratamientosController.PaymentStatus(treatment.total_a_pagar, paid + model.monto);
        }
        if (!ModelState.IsValid)
        {
            await LoadOptions(model.id_tratamiento, model.metodo_pago);
            return View(model);
        }

        model.fecha_pago = ClinicTime.ToUtc(model.fecha_pago);
        model.metodo_pago = model.metodo_pago.Trim().ToUpperInvariant();
        model.nro_comprobante = $"REC-{ClinicTime.Now:yyyyMMdd}-{Guid.NewGuid():N}"[..25].ToUpperInvariant();
        model.observacion = string.IsNullOrWhiteSpace(model.observacion) ? null : model.observacion.Trim();
        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var authId))
            model.id_usuario = await _context.usuarios.Where(u => u.auth_id == authId).Select(u => (int?)u.id_usuario).FirstOrDefaultAsync();
        _context.pagos.Add(model);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is PostgresException pg && pg.SqlState == "P0001")
        {
            ModelState.AddModelError(nameof(model.monto), "El saldo o estado del tratamiento cambió. Revíselo e intente de nuevo.");
            await LoadOptions(model.id_tratamiento, model.metodo_pago);
            return View(model);
        }
        TempData["Success"] = "Pago registrado.";
        return RedirectToAction("Details", "Tratamientos", new { id = treatment!.id_tratamiento });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var payment = await _context.pagos.FirstOrDefaultAsync(p => p.id_pago == id);
        if (payment == null) return NotFound();
        var treatment = await _context.tratamientos.FirstOrDefaultAsync(t => t.id_tratamiento == payment.id_tratamiento);
        if (treatment != null)
        {
            var paidAfter = (await _context.pagos.Where(p => p.id_tratamiento == payment.id_tratamiento)
                .SumAsync(p => (decimal?)p.monto) ?? 0m) - payment.monto;
            treatment.estado = TratamientosController.PaymentStatus(treatment.total_a_pagar, paidAfter);
        }
        _context.pagos.Remove(payment);
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (DatabaseWriteFeedback.DescribeConstraint(ex) is string message)
        {
            TempData["Error"] = message;
            return RedirectToAction(nameof(Index));
        }
        TempData["Success"] = "Pago eliminado y saldo actualizado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ReceiptPdf(int id)
    {
        var payment = await _context.pagos.AsNoTracking()
            .Include(p => p.tratamiento_navigation).ThenInclude(t => t!.paciente_navigation)
            .Include(p => p.tratamiento_navigation).ThenInclude(t => t!.cita_navigation)
                .ThenInclude(c => c!.cita_navigation).ThenInclude(c => c!.servicio_navigation)
            .FirstOrDefaultAsync(p => p.id_pago == id);
        if (payment == null) return NotFound();

        var treatment = payment.tratamiento_navigation;
        var patient = treatment?.paciente_navigation;
        var appointment = treatment?.cita_navigation?.cita_navigation;
        var receiptNumber = string.IsNullOrWhiteSpace(payment.nro_comprobante)
            ? $"REC-{payment.fecha_pago:yyyyMMdd}-{payment.id_pago:D6}"
            : payment.nro_comprobante;
        var pdf = BuildReceiptPdf(new ReceiptPdfData(
            receiptNumber,
            ClinicTime.FromUtc(payment.fecha_pago),
            $"{patient?.nombres} {patient?.apellidos}".Trim(),
            payment.id_tratamiento,
            treatment?.descripcion ?? appointment?.servicio_navigation?.nombre ?? "Atencion odontologica",
            appointment == null ? "No disponible" : ClinicTime.FromUtc(appointment.fecha_hora_inicio).ToString("dd/MM/yyyy HH:mm"),
            payment.metodo_pago,
            payment.monto,
            payment.observacion));
        return File(pdf, "application/pdf", $"comprobante-{receiptNumber}.pdf");
    }

    private sealed record ReceiptPdfData(string ReceiptNumber, DateTime Date, string Patient, int TreatmentId,
        string Treatment, string Appointment, string Method, decimal Amount, string? Observation);

    private static byte[] BuildReceiptPdf(ReceiptPdfData data)
    {
        var content = new StringBuilder();
        content.Append("q\n0.04 0.50 0.55 rg\n0 716 612 76 re f\nQ\n");
        PdfText(content, "MAS SONRISA", 24, 42, 758, true, "1 1 1 rg");
        PdfText(content, "CLINICA DENTAL", 10, 43, 738, false, "0.82 1 0.97 rg");
        PdfText(content, "RECIBO DE PAGO", 18, 42, 684, true, "0.04 0.25 0.25 rg");
        PdfText(content, $"Comprobante  {data.ReceiptNumber}", 10, 42, 660, false, "0.35 0.43 0.45 rg");
        PdfText(content, $"Fecha  {data.Date:dd/MM/yyyy HH:mm}", 10, 395, 660, false, "0.35 0.43 0.45 rg");

        content.Append("q\n0.94 0.98 0.97 rg\n42 572 528 58 re f\nQ\n");
        PdfText(content, "PACIENTE", 8, 58, 612, true, "0.04 0.50 0.55 rg");
        PdfText(content, data.Patient.Length == 0 ? "No indicado" : data.Patient, 13, 58, 590, true, "0.08 0.18 0.18 rg");
        PdfText(content, $"Tratamiento #{data.TreatmentId}  ·  {data.Treatment}", 10, 58, 548, false, "0.25 0.35 0.36 rg");

        PdfText(content, "DETALLE DE LA ATENCION", 8, 42, 510, true, "0.04 0.50 0.55 rg");
        PdfText(content, "Cita relacionada", 10, 58, 480, false, "0.35 0.43 0.45 rg");
        PdfText(content, data.Appointment, 10, 240, 480, true, "0.08 0.18 0.18 rg");
        PdfText(content, "Metodo de pago", 10, 58, 452, false, "0.35 0.43 0.45 rg");
        PdfText(content, data.Method, 10, 240, 452, true, "0.08 0.18 0.18 rg");
        PdfText(content, "Observacion", 10, 58, 424, false, "0.35 0.43 0.45 rg");
        PdfText(content, string.IsNullOrWhiteSpace(data.Observation) ? "-" : data.Observation!, 10, 240, 424, false, "0.08 0.18 0.18 rg");

        content.Append("q\n0.88 0.96 0.94 rg\n42 330 528 66 re f\nQ\n");
        PdfText(content, "TOTAL RECIBIDO", 10, 62, 370, true, "0.04 0.35 0.35 rg");
        PdfText(content, $"$ {data.Amount.ToString("N2", CultureInfo.InvariantCulture)}", 25, 350, 352, true, "0.04 0.50 0.40 rg");
        PdfText(content, "Pago aplicado al saldo del tratamiento", 9, 62, 345, false, "0.25 0.43 0.40 rg");
        PdfText(content, "Gracias por confiar en Más Sonrisa", 11, 42, 275, true, "0.04 0.25 0.25 rg");
        PdfText(content, "Este documento es un recibo interno de pago y no sustituye una factura fiscal.", 8, 42, 62, false, "0.45 0.52 0.53 rg");
        PdfText(content, "Más Sonrisa  ·  Clínica Dental  ·  Bolivia", 8, 42, 46, false, "0.45 0.52 0.53 rg");

        var stream = Encoding.ASCII.GetBytes(content.ToString());
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>",
            $"<< /Length {stream.Length} >>\nstream\n{Encoding.ASCII.GetString(stream)}endstream"
        };
        using var output = new MemoryStream();
        WriteAscii(output, "%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(output.Position);
            WriteAscii(output, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xrefOffset = output.Position;
        WriteAscii(output, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
            WriteAscii(output, $"{offset:D10} 00000 n \n");
        WriteAscii(output, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF");
        return output.ToArray();
    }

    private static void PdfText(StringBuilder content, string text, int size, int x, int y, bool bold, string color)
    {
        content.Append(color).Append('\n');
        content.Append("BT\n/").Append(bold ? "F2" : "F1").Append(' ').Append(size).Append(" Tf\n")
            .Append(x).Append(' ').Append(y).Append(" Td\n(")
            .Append(EscapePdfText(StripDiacritics(text))).Append(") Tj\nET\n");
    }

    private static string EscapePdfText(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("(", "\\(", StringComparison.Ordinal)
        .Replace(")", "\\)", StringComparison.Ordinal);

    private static string StripDiacritics(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        return new string(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    }

    private static void WriteAscii(Stream stream, string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        stream.Write(bytes, 0, bytes.Length);
    }

    private async Task LoadOptions(int selectedId, string? selectedMethod = null)
    {
        var treatments = await _context.tratamientos.AsNoTracking()
            .Include(t => t.paciente_navigation)
            .Include(t => t.cita_navigation).ThenInclude(c => c!.cita_navigation)
                .ThenInclude(c => c!.servicio_navigation)
            .OrderByDescending(t => t.creado_en).ToListAsync();

        // Aggregate in SQL without capturing an array of ids in the LINQ predicate.
        // This avoids the EF parameter-evaluation exception and remains efficient for the UI.
        var treatmentTotals = await _context.pagos.AsNoTracking()
            .GroupBy(p => p.id_tratamiento)
            .Select(g => new { Id = g.Key, Paid = g.Sum(p => p.monto) })
            .ToListAsync();
        var paidByTreatment = treatmentTotals.ToDictionary(x => x.Id, x => x.Paid);
        var balanceOptions = treatments
            .Where(t => t.estado != "ANULADO")
            .Select(t =>
            {
                var paid = paidByTreatment.TryGetValue(t.id_tratamiento, out var totalPaid) ? totalPaid : 0m;
                var balance = Math.Max(0m, t.total_a_pagar - paid);
                var status = TratamientosController.PaymentStatus(t.total_a_pagar, paid);
                return new SelectListItem
                {
                    Value = t.id_tratamiento.ToString(),
                    Text = $"#{t.id_tratamiento} · {t.paciente_navigation?.apellidos}, {t.paciente_navigation?.nombres} · {t.cita_navigation?.cita_navigation?.servicio_navigation?.nombre ?? "Atención"} · {status} · saldo {balance:N2}",
                    Disabled = balance <= 0,
                    Selected = t.id_tratamiento == selectedId
                };
            })
            .OrderBy(x => x.Disabled)
            .ThenBy(x => x.Text)
            .ToList();
        ViewBag.Tratamientos = balanceOptions;
        ViewBag.MetodosPago = new SelectList(Metodos, selectedMethod ?? "EFECTIVO");
    }
}
