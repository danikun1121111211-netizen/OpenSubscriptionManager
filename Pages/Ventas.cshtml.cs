using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Globalization;
using StreamingWeb.Data;

namespace StreamingWeb.Pages
{
    [Authorize(Roles = "Administrador")]
    public class VentasModel : PageModel
    {
        private readonly ApplicationDbContext _db;
        public VentasModel(ApplicationDbContext db) { _db = db; }

        public record ClienteOpcion(int Id, string Nombre, string Numero, string Telegram);
        public record CuentaOpcion(int Id, string Plataforma, string Correo, string TipoCuenta,
            string Plan, string Estado, DateTime? FechaVencimiento, int Ocupados, int Reservados);

        public class RegistroVentaInput
        {
            public int ClienteId { get; set; }
            public int CuentaStreamingId { get; set; }
            public string TipoCuenta { get; set; } = "";
            public string Perfil { get; set; } = "";
            public string Pin { get; set; } = "";
            public string Moneda { get; set; } = "PEN";
            public string PrecioTexto { get; set; } = "";
            public DateTime FechaInicio { get; set; }
            public DateTime FechaVencimiento { get; set; }
            public string Observacion { get; set; } = "";
        }

        [BindProperty]
        public RegistroVentaInput Datos { get; set; } = new();

        public List<ClienteOpcion> ClientesOpciones { get; set; } = new();
        public List<CuentaOpcion> CuentasOpciones { get; set; } = new();

        public async Task OnGetAsync()
        {
            ClientesOpciones = await _db.Clientes.AsNoTracking()
                .OrderBy(c => c.Nombre)
                .Select(c => new ClienteOpcion(c.Id, c.Nombre, c.Numero ?? "", c.Telegram ?? ""))
                .ToListAsync();

            var hoy = DateTime.Today;
            var ocupaciones = await _db.Ventas.AsNoTracking()
                .Where(v => v.Estado == "Activa" && v.FechaVencimiento >= hoy)
                .GroupBy(v => v.CuentaStreamingId)
                .Select(g => new { CuentaId = g.Key, Total = g.Count() })
                .ToDictionaryAsync(x => x.CuentaId, x => x.Total);

            // Las ventas vencidas con promesa vigente y reserva activa también bloquean cupo.
            // Se toman solo las vencidas para evitar contar dos veces la misma venta.
            var reservasPorCuenta = new Dictionary<int, int>();
            await using (var conexion = new Microsoft.Data.SqlClient.SqlConnection(_db.Database.GetConnectionString()))
            {
                await conexion.OpenAsync();
                await using var comando = new Microsoft.Data.SqlClient.SqlCommand(@"
SELECT v.CuentaStreamingId, COUNT(DISTINCT v.Id)
FROM dbo.Ventas v
INNER JOIN dbo.SeguimientosCobro s ON s.VentaId = v.Id
WHERE v.Estado = N'Activa' AND v.FechaVencimiento < @hoy
  AND s.Estado = N'Pendiente' AND s.ReservarPerfil = 1
  AND s.FechaPrometida >= @hoy
GROUP BY v.CuentaStreamingId", conexion);
                comando.Parameters.Add("@hoy", SqlDbType.Date).Value = hoy;
                await using var lector = await comando.ExecuteReaderAsync();
                while (await lector.ReadAsync())
                    reservasPorCuenta[lector.GetInt32(0)] = lector.GetInt32(1);
            }

            var cuentas = await _db.CuentasStreaming.AsNoTracking()
                .OrderBy(c => c.Plataforma).ThenBy(c => c.Correo)
                .Select(c => new { c.Id, c.Plataforma, c.Correo, c.TipoCuenta,
                    c.Plan, c.Estado, c.FechaVencimiento })
                .ToListAsync();

            CuentasOpciones = cuentas.Select(c => new CuentaOpcion(
                c.Id, c.Plataforma, c.Correo, c.TipoCuenta,
                c.Plan, c.Estado, c.FechaVencimiento,
                ocupaciones.GetValueOrDefault(c.Id, 0) + reservasPorCuenta.GetValueOrDefault(c.Id, 0),
                reservasPorCuenta.GetValueOrDefault(c.Id, 0)
            )).ToList();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            string? error = null;
            var tipo = (Datos.TipoCuenta ?? "").Trim();
            var perfil = (Datos.Perfil ?? "").Trim();
            var pin = (Datos.Pin ?? "").Trim();
            var observacion = (Datos.Observacion ?? "").Trim();

            // El navegador envia decimales con punto (por ejemplo 10.00).
            // Evitamos que la cultura regional interprete el punto como miles.
            bool precioValido = decimal.TryParse(
                Datos.PrecioTexto,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out decimal precio);

            if (Datos.ClienteId <= 0 || Datos.CuentaStreamingId <= 0)
                error = "Selecciona el cliente y la cuenta.";
            else if (tipo != "Perfil" && tipo != "Cuenta completa")
                error = "Tipo de cuenta no válido.";
            else if (tipo == "Perfil" && (perfil.Length == 0 || perfil.Length > 100))
                error = "Para una venta por perfil, escribe un nombre de perfil de hasta 100 caracteres.";
            else if (pin.Length > 30 || observacion.Length > 500)
                error = "El PIN o la observación exceden el límite permitido.";
            else if (Datos.Moneda != "PEN" && Datos.Moneda != "USD")
                error = "Moneda no válida.";
            else if (!precioValido || precio <= 0 || precio > 9999999999999999m)
                error = "Introduce un precio válido mayor que cero.";
            else if (Datos.FechaInicio == default || Datos.FechaVencimiento <= Datos.FechaInicio ||
                     (Datos.FechaVencimiento - Datos.FechaInicio).TotalDays > 3650)
                error = "Las fechas no son válidas (máximo 3650 días).";

            if (error != null) { TempData["VentaError"] = error; return RedirectToPage(Request.Query.ContainsKey("integrado") ? new { integrado = "1" } : null); }

            // La transacción serializable evita que dos solicitudes reserven el último cupo.
            await using var transaccion = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                if (!await _db.Clientes.AnyAsync(c => c.Id == Datos.ClienteId))
                    error = "El cliente ya no existe.";

                var cuenta = await _db.CuentasStreaming
                    .FirstOrDefaultAsync(c => c.Id == Datos.CuentaStreamingId);
                if (error == null && cuenta == null) error = "La cuenta ya no existe.";
                if (error == null && (cuenta!.Estado != "Activa" || cuenta.TipoCuenta != tipo))
                    error = "La cuenta no está activa o no corresponde al tipo elegido.";

                int capacidad = 0;
                if (cuenta != null)
                {
                    if (tipo == "Cuenta completa") capacidad = 1;
                    else if (cuenta.Plan.Equals("Premium", StringComparison.OrdinalIgnoreCase)) capacidad = 5;
                    else if (cuenta.Plan.Equals("Standard", StringComparison.OrdinalIgnoreCase) ||
                             cuenta.Plan.Equals("Estándar", StringComparison.OrdinalIgnoreCase)) capacidad = 3;
                }
                if (error == null && capacidad == 0)
                    error = "El plan de esta cuenta no tiene cupos configurados.";

                // Conserva la misma regla de cupos del selector: activas y no vencidas.
                // También bloquea solapamientos dentro del periodo de la nueva venta.
                var inicioConsulta = Datos.FechaInicio.Date < DateTime.Today
                    ? DateTime.Today : Datos.FechaInicio.Date;
                var ventasOcupadas = await _db.Ventas
                    .Where(v => v.CuentaStreamingId == Datos.CuentaStreamingId &&
                                v.Estado == "Activa" && v.FechaVencimiento >= inicioConsulta &&
                                v.FechaInicio <= Datos.FechaVencimiento)
                    .Select(v => new { v.Perfil })
                    .ToListAsync();

                var reservas = new List<string>();
                await using (var conReserva = new Microsoft.Data.SqlClient.SqlConnection(_db.Database.GetConnectionString()))
                {
                    await conReserva.OpenAsync();
                    await using var cmdReserva = new Microsoft.Data.SqlClient.SqlCommand(@"
SELECT v.Perfil FROM dbo.Ventas v
INNER JOIN dbo.SeguimientosCobro s ON s.VentaId=v.Id
WHERE v.CuentaStreamingId=@cuenta AND v.Estado=N'Activa'
  AND s.Estado=N'Pendiente' AND s.ReservarPerfil=1
  AND s.FechaPrometida >= @inicio AND v.FechaInicio <= @fin
  AND v.FechaVencimiento < @inicio", conReserva);
                    cmdReserva.Parameters.AddWithValue("@cuenta", Datos.CuentaStreamingId);
                    cmdReserva.Parameters.AddWithValue("@inicio", inicioConsulta);
                    cmdReserva.Parameters.AddWithValue("@fin", Datos.FechaVencimiento.Date);
                    await using var readerReserva = await cmdReserva.ExecuteReaderAsync();
                    while (await readerReserva.ReadAsync()) reservas.Add(readerReserva.IsDBNull(0) ? "" : readerReserva.GetString(0));
                }
                if (error == null && reservas.Any(p => tipo == "Cuenta completa" ||
                    string.Equals(p.Trim(), perfil, StringComparison.OrdinalIgnoreCase)))
                    error = "Este perfil está reservado por una promesa de renovación. Elige otro perfil.";
                if (error == null && ventasOcupadas.Count + reservas.Count >= capacidad)
                    error = "La cuenta no tiene cupos libres porque existen reservas de renovación.";

                if (error == null && ventasOcupadas.Count >= capacidad)
                    error = "La cuenta ya no tiene cupos disponibles.";

                if (error == null && tipo == "Perfil" && ventasOcupadas.Any(v =>
                    string.Equals((v.Perfil ?? "").Trim(), perfil, StringComparison.OrdinalIgnoreCase)))
                    error = "Ese nombre de perfil ya está ocupado en esta cuenta.";

                if (error != null)
                {
                    await transaccion.RollbackAsync();
                    TempData["VentaError"] = error;
                    return RedirectToPage(Request.Query.ContainsKey("integrado") ? new { integrado = "1" } : null);
                }

                var venta = new Venta
                {
                    ClienteId = Datos.ClienteId,
                    CuentaStreamingId = Datos.CuentaStreamingId,
                    Perfil = tipo == "Perfil" ? perfil : "",
                    Pin = tipo == "Perfil" ? pin : "",
                    Moneda = Datos.Moneda,
                    Precio = decimal.Round(precio, 2),
                    Costo = 0m, // Costo de compra: se gestionará posteriormente desde Cuentas Streaming.
                    FechaInicio = Datos.FechaInicio.Date,
                    FechaVencimiento = Datos.FechaVencimiento.Date,
                    Observacion = observacion,
                    Estado = "Activa",
                    Devolucion = 0m, // Aún no se ha pagado ninguna devolución.
                    FechaRegistro = DateTime.UtcNow
                };
                _db.Ventas.Add(venta);
                await _db.SaveChangesAsync();
                await transaccion.CommitAsync();
                TempData["VentaMensaje"] = "Venta registrada correctamente. Se actualizó la disponibilidad de perfiles.";
                return RedirectToPage(Request.Query.ContainsKey("integrado") ? new { integrado = "1", guardado = "1" } : null);
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is Microsoft.Data.SqlClient.SqlException)
            {
                await transaccion.RollbackAsync();
                TempData["VentaError"] = "No se pudo guardar la venta. Otro registro pudo ocupar el cupo; actualiza y vuelve a intentarlo.";
                return RedirectToPage(Request.Query.ContainsKey("integrado") ? new { integrado = "1" } : null);
            }
        }
    }
}
