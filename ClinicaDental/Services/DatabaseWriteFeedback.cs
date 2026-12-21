using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClinicaDental.Services;

public static class DatabaseWriteFeedback
{
    public static string? DescribeConstraint(DbUpdateException exception) =>
        exception.GetBaseException() is PostgresException postgres ? postgres.SqlState switch
        {
            "23503" => "El registro tiene datos relacionados. Revisa sus relaciones antes de eliminarlo.",
            "23505" => "Ya existe un registro con esos datos.",
            "23502" => "Falta un dato obligatorio.",
            "23P01" => "El horario ya está ocupado. Selecciona otro horario.",
            _ => null
        } : null;
}
