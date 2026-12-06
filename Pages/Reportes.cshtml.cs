using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StreamingWeb.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace StreamingWeb.Pages;

[Authorize(Roles = "Administrador")]
public class ReportesModel : PageModel
{
    private readonly ApplicationDbContext _db;
    public ReportesModel(ApplicationDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public string Vista { get; set; } = "General";
    [BindProperty(SupportsGet = true)] public string Plataforma { get; set; } = "";
    [BindProperty(SupportsGet = true)] public string Estado { get; set; } = "";
    [BindProperty(SupportsGet = true)] public string Plan { get; set; } = "";
    [BindProperty(SupportsGet = true)] public int? ClienteId { get; set; }
    [BindProperty(SupportsGet = true)] public string Periodo { get; set; } = "180";
    [BindProperty(SupportsGet = true)] public int Pagina { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public int AnioGrafico { get; set; } = DateTime.Today.Year;

    public record Movimiento(int Id, DateTime Fecha, string Cliente, string Plataforma, string Correo,
        string Plan, string TipoCuenta, string Moneda, decimal Precio, decimal Devolucion,
        string Estado, DateTime Vence);
    public record PlataformaUso(string Nombre, int Cuentas, int Cupos, int Ocupados, decimal Soles, decimal Dolares);
    public record MesMonto(string Mes, decimal Soles, decimal Dolares);

    public List<string> Plataformas { get; set; } = new();
    public List<(int Id, string Nombre)> Clientes { get; set; } = new();
    public List<Movimiento> Movimientos { get; set; } = new();
    public List<PlataformaUso> Uso { get; set; } = new();
    public List<MesMonto> Meses { get; set; } = new();
    public int TotalClientes { get; set; }
    public int CuentasTotal { get; set; }
    public int CuentasActivas { get; set; }
    public int CuentasSuspendidas { get; set; }
    public int CuentasVencidas { get; set; }
    public int Cupos { get; set; }
    public int CuposOcupados { get; set; }
    public int TotalVentas { get; set; }
    public decimal TotalSoles { get; set; }
    public decimal TotalDolares { get; set; }
    public decimal DevolucionesSoles { get; set; }
    public decimal DevolucionesDolares { get; set; }
    public int TotalPaginas { get; set; }
    public DateTime? FechaDesde { get; set; }
    public DateTime Hoy { get; set; } = DateTime.Today;

    public static string Dinero(decimal n) => n.ToString("N2", CultureInfo.GetCultureInfo("en-US"));
    public static int Capacidad(string tipo, string plan) => tipo == "Cuenta completa" ? 1 :
        plan.Equals("Premium", StringComparison.OrdinalIgnoreCase) ? 5 :
        plan.Equals("Standard", StringComparison.OrdinalIgnoreCase) || plan.Equals("Estándar", StringComparison.OrdinalIgnoreCase) ? 3 : 0;

    public async Task OnGetAsync()
    {
        if (AnioGrafico < 2020 || AnioGrafico > DateTime.Today.Year + 5) AnioGrafico = DateTime.Today.Year;
        if (Vista is not ("General" or "Ventas" or "Cuentas")) Vista = "General";
        if (Periodo is not ("7" or "30" or "90" or "180" or "365" or "Todos")) Periodo = "180";
        FechaDesde = Periodo == "Todos" ? null : Hoy.AddDays(-int.Parse(Periodo, CultureInfo.InvariantCulture));

        var cuentas = await _db.CuentasStreaming.AsNoTracking()
            .Select(c => new { c.Id, c.Plataforma, c.Correo, c.Plan, c.TipoCuenta, c.Estado, c.FechaVencimiento })
            .ToListAsync();
        Plataformas = cuentas.Select(c => c.Plataforma).Distinct().OrderBy(s => s).ToList();
        Clientes = (await _db.Clientes.AsNoTracking().OrderBy(c => c.Nombre)
            .Select(c => new { c.Id, c.Nombre }).ToListAsync())
            .Select(c => (c.Id, c.Nombre)).ToList();
        if (!Plataformas.Contains(Plataforma)) Plataforma = "";
        if (Estado is not ("Activa" or "Vencida" or "Cancelada" or "Suspendida")) Estado = "";
        if (Plan is not ("Premium" or "Standard")) Plan = "";
        if (ClienteId.HasValue && Clientes.All(c => c.Id != ClienteId.Value)) ClienteId = null;

        TotalClientes = Clientes.Count;
        var ventasRaw = await _db.Ventas.AsNoTracking().Select(v => new {
            v.Id, v.ClienteId, Cliente = v.Cliente.Nombre,
            v.CuentaStreamingId, Plataforma = v.CuentaStreaming.Plataforma,
            Correo = v.CuentaStreaming.Correo, Plan = v.CuentaStreaming.Plan,
            TipoCuenta = v.CuentaStreaming.TipoCuenta,
            v.Moneda, v.Precio, v.Devolucion, v.Estado,
            v.FechaInicio, v.FechaVencimiento, v.FechaRegistro, v.Observacion
        }).ToListAsync();

        // Cobros historicos: si una venta ya tiene historial, no sumar otra vez Venta.Precio.
        // Una venta sin historial es una venta nueva o anterior no renovada.
        var cobrosGuardados = new List<(int VentaId, DateTime FechaCobro, DateTime InicioPeriodo, decimal Importe, string Tipo)>();
        await using (var conCobros = new SqlConnection(_db.Database.GetConnectionString()))
        {
            await conCobros.OpenAsync();
            await using var cmdCobros = new SqlCommand(
                "SELECT VentaId, FechaCobro, FechaInicio, Importe, Tipo FROM dbo.CobrosVenta", conCobros);
            await using var cursor = await cmdCobros.ExecuteReaderAsync();
            while (await cursor.ReadAsync())
                cobrosGuardados.Add((cursor.GetInt32(0), cursor.GetDateTime(1), cursor.GetDateTime(2), cursor.GetDecimal(3), cursor.GetString(4)));
        }
        // Misma regla de asignacion comercial que _DashboardGanancias.cshtml:
        // venta nueva => mes de inicio; renovacion => inicio del periodo renovado.
        // NoRenovar no modifica el mes comercial.
        DateTime FechaComercialLegacy(int id, DateTime inicioPeriodo, DateTime fechaRegistro, string? observacion, bool tieneHistorial)
        {
            return inicioPeriodo;
        }
        var cobrosPorVentaGuardados = cobrosGuardados.GroupBy(c => c.VentaId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var cobros = new List<(int VentaId, DateTime Fecha, decimal Importe)>();
        foreach (var v in ventasRaw)
        {
            cobrosPorVentaGuardados.TryGetValue(v.Id, out var historial);
            var saldo = historial?.FirstOrDefault(c => c.Tipo == "SaldoAnterior");
            bool tieneSaldo = historial != null && historial.Any(c => c.Tipo == "SaldoAnterior");
            var fechaOriginal = tieneSaldo ? saldo!.Value.InicioPeriodo : v.FechaInicio;
            var importeOriginal = tieneSaldo ? saldo!.Value.Importe : v.Precio;
            cobros.Add((v.Id, FechaComercialLegacy(v.Id, fechaOriginal, v.FechaRegistro, v.Observacion, historial != null && historial.Count > 0), importeOriginal));
            if (historial != null)
            {
                foreach (var renovacion in historial.Where(c => c.Tipo == "Renovacion"))
                    cobros.Add((v.Id, renovacion.InicioPeriodo, renovacion.Importe));
            }
        }
        var cobrosPorVenta = cobros.GroupBy(c => c.VentaId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Importe));

        var actual = cuentas.Where(c => string.IsNullOrEmpty(Plataforma) || c.Plataforma == Plataforma)
            .Where(c => string.IsNullOrEmpty(Plan) || c.Plan == Plan).ToList();
        var ocupadosCuenta = ventasRaw.Where(v => v.Estado == "Activa" && v.FechaInicio.Date <= Hoy && v.FechaVencimiento.Date > Hoy)
            .GroupBy(v => v.CuentaStreamingId).ToDictionary(g => g.Key, g => g.Count());
        if (!string.IsNullOrEmpty(Estado))
            actual = actual.Where(c => Estado switch {
                "Suspendida" => c.Estado == "Suspendida",
                "Vencida" => c.Estado == "Activa" && c.FechaVencimiento.HasValue && c.FechaVencimiento.Value.Date <= Hoy,
                "Activa" => c.Estado == "Activa" && (!c.FechaVencimiento.HasValue || c.FechaVencimiento.Value.Date > Hoy),
                _ => false
            }).ToList();
        CuentasTotal = actual.Count;
        CuentasSuspendidas = actual.Count(c => c.Estado == "Suspendida");
        CuentasVencidas = actual.Count(c => c.Estado == "Activa" && c.FechaVencimiento.HasValue && c.FechaVencimiento.Value.Date <= Hoy);
        CuentasActivas = CuentasTotal - CuentasSuspendidas - CuentasVencidas;
        Cupos = actual.Sum(c => Capacidad(c.TipoCuenta, c.Plan));
        CuposOcupados = actual.Sum(c => Math.Min(Capacidad(c.TipoCuenta, c.Plan), ocupadosCuenta.GetValueOrDefault(c.Id)));

        string EstadoVenta(string e, DateTime vence) => e is "Cancelada" or "Cancelado" ? "Cancelada" :
            e == "Activa" && vence.Date <= Hoy ? "Vencida" : e;
        var ventasFiltradas = ventasRaw.Where(v => (!FechaDesde.HasValue ||
                    cobros.Any(c => c.VentaId == v.Id && c.Fecha.Date >= FechaDesde.Value))
                && (string.IsNullOrEmpty(Plataforma) || v.Plataforma == Plataforma)
                && (string.IsNullOrEmpty(Plan) || v.Plan == Plan)
                && (!ClienteId.HasValue || v.ClienteId == ClienteId.Value)
                && (string.IsNullOrEmpty(Estado) || EstadoVenta(v.Estado, v.FechaVencimiento) == Estado))
            .OrderByDescending(v => v.FechaRegistro).ThenByDescending(v => v.Id).ToList();

        TotalVentas = ventasFiltradas.Count;
        var idsFiltrados = ventasFiltradas.Select(v => v.Id).ToHashSet();
        var importesFiltrados = cobros.Where(c => idsFiltrados.Contains(c.VentaId) &&
            (!FechaDesde.HasValue || c.Fecha.Date >= FechaDesde.Value)).ToList();
        var monedaPorVenta = ventasRaw.ToDictionary(v => v.Id, v => v.Moneda);
        TotalSoles = importesFiltrados.Where(c => monedaPorVenta[c.VentaId] == "PEN").Sum(c => c.Importe);
        TotalDolares = importesFiltrados.Where(c => monedaPorVenta[c.VentaId] == "USD").Sum(c => c.Importe);
        DevolucionesSoles = ventasFiltradas.Where(v => v.Moneda == "PEN").Sum(v => v.Devolucion);
        DevolucionesDolares = ventasFiltradas.Where(v => v.Moneda == "USD").Sum(v => v.Devolucion);

        Uso = actual.GroupBy(c => c.Plataforma).Select(g => new PlataformaUso(g.Key, g.Count(),
            g.Sum(c => Capacidad(c.TipoCuenta, c.Plan)),
            g.Sum(c => Math.Min(Capacidad(c.TipoCuenta, c.Plan), ocupadosCuenta.GetValueOrDefault(c.Id))),
            ventasFiltradas.Where(v => v.Plataforma == g.Key && v.Moneda == "PEN").Sum(v => cobrosPorVenta.GetValueOrDefault(v.Id)),
            ventasFiltradas.Where(v => v.Plataforma == g.Key && v.Moneda == "USD").Sum(v => cobrosPorVenta.GetValueOrDefault(v.Id))))
            .OrderByDescending(g => g.Cuentas).ThenBy(g => g.Nombre).Take(8).ToList();

        // El grafico anual usa enero-diciembre del ano seleccionado.
        // Respeta filtros de cliente, plataforma, plan y estado, sin recortar
        // meses futuros por el filtro independiente "Periodo" del listado/KPI.
        var idsGrafico = ventasRaw.Where(v =>
                (string.IsNullOrEmpty(Plataforma) || v.Plataforma == Plataforma) &&
                (string.IsNullOrEmpty(Plan) || v.Plan == Plan) &&
                (!ClienteId.HasValue || v.ClienteId == ClienteId.Value) &&
                (string.IsNullOrEmpty(Estado) || EstadoVenta(v.Estado, v.FechaVencimiento) == Estado))
            .Select(v => v.Id).ToHashSet();
        var cobrosGrafico = cobros.Where(c => idsGrafico.Contains(c.VentaId)).ToList();
        Meses = Enumerable.Range(1, 12)
            .Select(m => new DateTime(AnioGrafico, m, 1))
            .Select(d => new MesMonto(d.ToString("MMM", CultureInfo.GetCultureInfo("es-PE")),
                cobrosGrafico.Where(c => monedaPorVenta[c.VentaId] == "PEN" && c.Fecha.Year == d.Year && c.Fecha.Month == d.Month).Sum(c => c.Importe),
                cobrosGrafico.Where(c => monedaPorVenta[c.VentaId] == "USD" && c.Fecha.Year == d.Year && c.Fecha.Month == d.Month).Sum(c => c.Importe))).ToList();

        TotalPaginas = Math.Max(1, (TotalVentas + 9) / 10);
        Pagina = Math.Clamp(Pagina, 1, TotalPaginas);
        Movimientos = ventasFiltradas.Skip((Pagina - 1) * 10).Take(10)
            .Select(v => new Movimiento(v.Id, v.FechaRegistro, v.Cliente ?? "", v.Plataforma, v.Correo,
                v.Plan, v.TipoCuenta, v.Moneda, cobrosPorVenta.GetValueOrDefault(v.Id), v.Devolucion, EstadoVenta(v.Estado, v.FechaVencimiento), v.FechaVencimiento)).ToList();
    }
}
