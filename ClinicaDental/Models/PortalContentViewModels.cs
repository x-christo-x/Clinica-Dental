using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ClinicaDental.Models;

public sealed class PortalContentAdminViewModel
{
    public List<portal_contenido> Items { get; init; } = [];
    public List<SelectListItem> Specialists { get; init; } = [];
    public List<SelectListItem> Services { get; init; } = [];
}

public sealed class PortalHomeViewModel
{
    public List<PortalHomeCardViewModel> Specialists { get; init; } = [];
    public List<PortalHomeCardViewModel> Services { get; init; } = [];
}

public sealed class PortalHomeCardViewModel
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? ImageUrl { get; init; }
    public string? Subtitle { get; init; }
}
