using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StreamingWeb.Data;
using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace StreamingWeb.Pages
{
    [Authorize(Roles = "Administrador")]
    public class HistorialVentasModel : PageModel
    {
        private readonly ApplicationDbContext _db;
        public HistorialVentasModel(ApplicationDbContext db) { _db = db; }

        public record VentaFila(
            int Id, int ClienteId, int CuentaStreamingId, string Cliente, string Numero, string Telegram, string Plataforma,
            string Correo, string Plan, string TipoCuenta, string Perfil, string Pin,
            string Moneda, decimal Precio, decimal DevolucionReal, string Observacion,
            DateTime FechaInicio, DateTime FechaVencimiento, string Estado,
            bool NoRenovar, int DiasTotales, int DiasUsados, int DiasRestantes,
            decimal GananciaPorUso, decimal DevolucionEstimada, string EstadoVisual);

        public record ClienteEditar(int Id, string Nombre, string Numero, string Telegram);
        public record CuentaEditar(int Id, string Plataforma, string Correo, string Plan, string TipoCuenta, string Estado, DateTime? FechaVencimiento, int Ocupados);
        public List<ClienteEditar> ClientesEditar { get; set; } = new();
        public List<CuentaEditar> CuentasEditar { get; set; } = new();
        // Misma fuente de logos que Cuentas Streaming: catálogo de plataformas.
        public Dictionary<string, string> LogosPorPlataforma { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public string LogoDe(string? plataforma)
        {
            if (string.IsNullOrWhiteSpace(plataforma)) return "";
            if (LogosPorPlataforma.TryGetValue(plataforma, out var ruta) &&
                !string.IsNullOrWhiteSpace(ruta)) return ruta;

            if (plataforma == "HBO") return "/img/plataformas/hbo.svg";
            if (plataforma == "DIRECTV GO") return "/img/plataformas/directvgo.svg";
            return CuentasStreamingModel.Dominios.TryGetValue(plataforma, out var dominio)
                ? $"https://www.google.com/s2/favicons?domain={dominio}&sz=128"
                : "";
        }

        public record SeguimientoPago(int VentaId, DateTime FechaPrometida, string Nota, string Estado, int DiasRenovacion, decimal ImportePendiente, bool ReservarPerfil);
        public Dictionary<int, SeguimientoPago> Seguimientos { get; set; } = new();
        public List<(int Id, string Cliente, string Plataforma, DateTime Fecha, string Nota)> CobrosVencidos { get; set; } = new();
        public int CobrosPendientes { get; set; }

        private async Task CargarSeguimientosAsync()
        {
            await using var conexion = new SqlConnection(_db.Database.GetConnectionString());
            await conexion.OpenAsync();
            await using var comando = new SqlCommand(
                "SELECT VentaId, FechaPrometida, Nota, Estado, ISNULL(DiasRenovacion,30), ISNULL(ImportePendiente,0), ISNULL(ReservarPerfil,0) FROM dbo.SeguimientosCobro", conexion);
            await using var lector = await comando.ExecuteReaderAsync();
            while (await lector.ReadAsync())
            {
                var dato = new SeguimientoPago(lector.GetInt32(0), lector.GetDateTime(1),
                    lector.IsDBNull(2) ? "" : lector.GetString(2), lector.GetString(3), lector.GetInt32(4), lector.GetDecimal(5), lector.GetBoolean(6));
                Seguimientos[dato.VentaId] = dato;
            }
        }

        public List<VentaFila> Ventas { get; set; } = new();
        public int Total { get; set; }
        public int Activas { get; set; }
        public int Vencidas { get; set; }
        public int NoRenovables { get; set; }
        public string Busqueda { get; set; } = "";
        public string Filtro { get; set; } = "Todas";
        public string PlataformaFiltro { get; set; } = "";
        public List<string> PlataformasFiltro { get; set; } = new();

        public async Task OnGetAsync(string? buscar, string? estado, string? plataforma)
        {
            Busqueda = (buscar ?? "").Trim();
            PlataformaFiltro = (plataforma ?? "").Trim();
            if (PlataformaFiltro.Length > 100) PlataformaFiltro = "";
            if (Busqueda.Length > 100) Busqueda = Busqueda[..100];
            Filtro = estado is "Activas" or "Vencen hoy" or "Vencidas" or "Vencen hoy y vencidas" or "Canceladas" or "No renovar" ? estado : "Todas";

            LogosPorPlataforma = await _db.Set<PlataformaCatalogo>()
                .AsNoTracking()
                .ToDictionaryAsync(p => p.Nombre, p => p.LogoRuta ?? "");

            ClientesEditar = await _db.Clientes.AsNoTracking()
                .OrderBy(c => c.Nombre)
                .Select(c => new ClienteEditar(c.Id, c.Nombre, c.Numero ?? "", c.Telegram ?? ""))
                .ToListAsync();
            var hoyOcupacion = DateTime.Today;
            var ocupacionPorCuenta = await _db.Ventas.AsNoTracking()
                .Where(v => v.Estado == "Activa" && v.FechaVencimiento >= hoyOcupacion)
                .GroupBy(v => v.CuentaStreamingId)
                .Select(g => new { Id = g.Key, Cantidad = g.Count() })
                .ToDictionaryAsync(x => x.Id, x => x.Cantidad);
            var cuentasEditarDb = await _db.CuentasStreaming.AsNoTracking()
                .OrderBy(c => c.Plataforma).ThenBy(c => c.Correo)
                .Select(c => new { c.Id, c.Plataforma, c.Correo, c.Plan,
                    c.TipoCuenta, c.Estado, c.FechaVencimiento })
                .ToListAsync();
            CuentasEditar = cuentasEditarDb.Select(c => new CuentaEditar(
                c.Id, c.Plataforma, c.Correo, c.Plan, c.TipoCuenta,
                c.Estado, c.FechaVencimiento, ocupacionPorCuenta.GetValueOrDefault(c.Id, 0)
            )).ToList();

            var datos = await _db.Ventas.AsNoTracking()
                .OrderByDescending(v => v.FechaRegistro).ThenByDescending(v => v.Id)
                .Select(v => new {
                    v.Id, v.ClienteId, v.CuentaStreamingId, Cliente = v.Cliente.Nombre,
                    Numero = v.Cliente.Numero, Telegram = v.Cliente.Telegram,
                    Plataforma = v.CuentaStreaming.Plataforma,
                    Correo = v.CuentaStreaming.Correo,
                    Plan = v.CuentaStreaming.Plan,
                    TipoCuenta = v.CuentaStreaming.TipoCuenta,
                    v.Perfil, v.Pin, v.Moneda, v.Precio, v.Devolucion,
                    v.Observacion, v.FechaInicio, v.FechaVencimiento,
                    v.Estado, v.NoRenovar
                }).ToListAsync();

            DateTime hoy = DateTime.Today;
            var filas = datos.Select(v => {
                int dias = Math.Max(1, (v.FechaVencimiento.Date - v.FechaInicio.Date).Days);
                int usados = Math.Clamp((hoy - v.FechaInicio.Date).Days, 0, dias);
                int restantes = dias - usados;
                string estadoVisual = v.Estado is "Cancelada" or "Cancelado" ? "Cancelada"
                    : v.Estado != "Activa" ? v.Estado
                    : v.FechaVencimiento.Date < hoy ? "Vencida"
                    : v.FechaVencimiento.Date == hoy ? "Vence hoy" : "Activa";
                decimal estimada = Math.Round(v.Precio * restantes / dias, 2, MidpointRounding.AwayFromZero);
                return new VentaFila(v.Id, v.ClienteId, v.CuentaStreamingId, v.Cliente ?? "", v.Numero ?? "", v.Telegram ?? "",
                    v.Plataforma ?? "", v.Correo ?? "", v.Plan ?? "", v.TipoCuenta ?? "",
                    v.Perfil ?? "", v.Pin ?? "", v.Moneda ?? "PEN", v.Precio,
                    v.Devolucion, v.Observacion ?? "", v.FechaInicio, v.FechaVencimiento,
                    v.Estado ?? "", v.NoRenovar, dias, usados, restantes,
                    v.Precio - estimada, estimada, estadoVisual);
            }).ToList();

            PlataformasFiltro = filas.Select(v => v.Plataforma)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            if (PlataformaFiltro.Length > 0 &&
                !PlataformasFiltro.Contains(PlataformaFiltro, StringComparer.OrdinalIgnoreCase))
                PlataformaFiltro = "";

            Total = filas.Count;
            Activas = filas.Count(v => v.EstadoVisual is "Activa" or "Vence hoy");
            Vencidas = filas.Count(v => v.EstadoVisual == "Vencida");
            NoRenovables = filas.Count(v => v.NoRenovar);

            if (Busqueda.Length > 0)
                filas = filas.Where(v =>
                    v.Cliente.Contains(Busqueda, StringComparison.OrdinalIgnoreCase) ||
                    v.Plataforma.Contains(Busqueda, StringComparison.OrdinalIgnoreCase) ||
                    v.Correo.Contains(Busqueda, StringComparison.OrdinalIgnoreCase) ||
                    v.Perfil.Contains(Busqueda, StringComparison.OrdinalIgnoreCase) ||
                    v.Numero.Contains(Busqueda, StringComparison.OrdinalIgnoreCase)).ToList();
            if (PlataformaFiltro.Length > 0)
                filas = filas.Where(v => string.Equals(v.Plataforma, PlataformaFiltro,
                    StringComparison.OrdinalIgnoreCase)).ToList();
            if (Filtro != "Todas")
                filas = filas.Where(v => Filtro switch
                {
                    "No renovar" => v.NoRenovar,
                    "Activas" => v.EstadoVisual is "Activa" or "Vence hoy",
                    "Vencen hoy" => v.EstadoVisual == "Vence hoy",
                    "Vencidas" => v.EstadoVisual == "Vencida",
                    "Vencen hoy y vencidas" => v.EstadoVisual is "Vence hoy" or "Vencida",
                    "Canceladas" => v.EstadoVisual == "Cancelada",
                    _ => true
                }).ToList();
            await CargarSeguimientosAsync();
            CobrosPendientes = Seguimientos.Values.Count(x => x.Estado == "Pendiente");
            CobrosVencidos = datos
                .Where(v => Seguimientos.TryGetValue(v.Id, out var cobro) &&
                       cobro.Estado == "Pendiente" && cobro.FechaPrometida.Date <= hoy)
                .Select(v => {
                    var cobro = Seguimientos[v.Id];
                    return (v.Id, v.Cliente ?? "", v.Plataforma ?? "", cobro.FechaPrometida, cobro.Nota);
                }).OrderBy(x => x.FechaPrometida).ToList();
            Ventas = filas;
        }

        // Seguimiento de pago: la promesa no es un pago ni una renovación.
        public async Task<IActionResult> OnPostSeguimientoAsync(
            int id, DateTime fechaPrometida, string? nota, string? buscar, string? estado, string? plataforma,
             int diasRenovacion = 30, string? importePendiente = null, bool reservarPerfil = false)
        {
            nota = (nota ?? "").Trim();
            // Los input type=number envían punto decimal aun en equipos con cultura española.
            // Evita que 13.00 se interprete como 1300 o que falle el enlace del modelo.
            decimal importeValor = 0m;
            string importeTexto = (importePendiente ?? "").Trim().Replace(',', '.');
            if (importeTexto.Length > 0 &&
                (!System.Text.RegularExpressions.Regex.IsMatch(importeTexto, @"^\d{1,12}(\.\d{1,2})?$") ||
                 !decimal.TryParse(importeTexto, NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out importeValor)))
            {
                TempData["HvError"] = "Importe pendiente no válido. Escribe, por ejemplo, 13.00.";
                return RedirectToPage(new { buscar, estado, plataforma });
            }
            if (id <= 0 || fechaPrometida == default || fechaPrometida.Year < 2020 ||
                fechaPrometida.Year > 2100 || nota.Length > 500 || nota.Length == 0 ||
                diasRenovacion < 1 || diasRenovacion > 365 || importeValor < 0 || importeValor > 999999999999m)
            {
                TempData["HvError"] = "Ingresa una fecha válida y un comentario de hasta 500 caracteres.";
                return RedirectToPage(new { buscar, estado, plataforma });
            }
            if (!await _db.Ventas.AnyAsync(x => x.Id == id))
            {
                TempData["HvError"] = "La venta seleccionada no existe.";
                return RedirectToPage(new { buscar, estado, plataforma });
            }
            // La reserva no puede empezar después de haber liberado el perfil a otra venta.
            var vPromesa = await _db.Ventas.AsNoTracking().FirstAsync(x => x.Id == id);
            if (reservarPerfil)
            {
                if (vPromesa.Estado != "Activa" || fechaPrometida.Date < DateTime.Today ||
                    fechaPrometida.Date > vPromesa.FechaVencimiento.Date.AddDays(30))
                {
                    TempData["HvError"] = "La reserva requiere una venta activa y una fecha futura (máximo 30 días desde su vencimiento).";
                    return RedirectToPage(new { buscar, estado, plataforma });
                }
                bool conflicto = await _db.Ventas.AsNoTracking().AnyAsync(x =>
                    x.Id != id && x.CuentaStreamingId == vPromesa.CuentaStreamingId &&
                    x.Estado == "Activa" && x.FechaInicio.Date <= fechaPrometida.Date &&
                    x.FechaVencimiento.Date >= DateTime.Today &&
                    x.Perfil == vPromesa.Perfil);
                if (conflicto)
                {
                    TempData["HvError"] = "El perfil ya fue asignado a otra venta. No se puede reservar.";
                    return RedirectToPage(new { buscar, estado, plataforma });
                }
            }
            await using var conexion = new SqlConnection(_db.Database.GetConnectionString());
            await conexion.OpenAsync();
            const string sql = @"
UPDATE dbo.SeguimientosCobro SET FechaPrometida=@fecha, Nota=@nota,
 Estado=N'Pendiente', DiasRenovacion=@dias, ImportePendiente=@importe, ReservarPerfil=@reserva, FechaActualizacion=SYSDATETIME() WHERE VentaId=@id;
IF @@ROWCOUNT=0
 INSERT INTO dbo.SeguimientosCobro(VentaId, FechaPrometida, Nota, Estado, DiasRenovacion, ImportePendiente, ReservarPerfil)
 VALUES (@id, @fecha, @nota, N'Pendiente', @dias, @importe, @reserva);";
            await using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@fecha", SqlDbType.Date).Value = fechaPrometida.Date;
            cmd.Parameters.Add("@nota", SqlDbType.NVarChar, 500).Value = nota;
            cmd.Parameters.Add("@dias", SqlDbType.Int).Value = diasRenovacion;
            cmd.Parameters.Add("@importe", SqlDbType.Decimal).Value = importeValor;
            cmd.Parameters["@importe"].Precision = 18; cmd.Parameters["@importe"].Scale = 2;
            cmd.Parameters.Add("@reserva", SqlDbType.Bit).Value = reservarPerfil;
            await cmd.ExecuteNonQueryAsync();
            TempData["HvOk"] = "Recordatorio de cobro guardado. No se registró ningún pago ni renovación.";
            return RedirectToPage(new { buscar, estado, plataforma });
        }

        public async Task<IActionResult> OnPostMarcarCobradoAsync(int id, string? buscar, string? estado, string? plataforma)
        {
            await using var conexion = new SqlConnection(_db.Database.GetConnectionString());
            await conexion.OpenAsync();
            await using var cmd = new SqlCommand(@"
UPDATE dbo.SeguimientosCobro
SET Estado=N'Cobrado', ImportePendiente=0, FechaActualizacion=SYSDATETIME()
WHERE VentaId=@id AND Estado=N'Pendiente'", conexion);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            int afectados = await cmd.ExecuteNonQueryAsync();
            TempData[afectados > 0 ? "HvOk" : "HvError"] = afectados > 0
                ? "Seguimiento marcado como cobrado. Registra la renovación por separado si corresponde."
                : "No se encontró un seguimiento pendiente para esta venta.";
            return RedirectToPage(new { buscar, estado, plataforma });
        }

        // Guarda la fotografia del total legado la primera vez que se renueva esta venta.
        // Los cobros previos estan agrupados porque el sistema antiguo no guardaba pagos individuales.
        // Ejecutar SIEMPRE dentro de la transaccion de la renovacion.
        private async Task RegistrarCobroRenovacionAsync(Venta venta, decimal importe, DateTime fechaPago,
            DateTime inicioNuevo, DateTime venceNuevo, int dias)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync($@"
IF NOT EXISTS (SELECT 1 FROM dbo.CobrosVenta WITH (UPDLOCK, HOLDLOCK) WHERE VentaId={venta.Id})
BEGIN
    INSERT dbo.CobrosVenta(VentaId, Tipo, FechaCobro, Importe, Moneda, FechaInicio, FechaVencimiento, Dias)
    VALUES ({venta.Id}, N'SaldoAnterior', {venta.FechaRegistro}, {venta.Precio}, {venta.Moneda},
            {venta.FechaInicio}, {venta.FechaVencimiento}, DATEDIFF(day, {venta.FechaInicio}, {venta.FechaVencimiento}))
END
 IF EXISTS (
    SELECT 1 FROM dbo.CobrosVenta WITH (UPDLOCK, HOLDLOCK)
    WHERE VentaId={venta.Id} AND Tipo=N'Renovacion'
      AND FechaInicio={inicioNuevo} AND FechaVencimiento={venceNuevo}
)
    THROW 51001, 'Ya existe una renovacion para este periodo.', 1;
INSERT dbo.CobrosVenta(VentaId, Tipo, FechaCobro, Importe, Moneda, FechaInicio, FechaVencimiento, Dias)
VALUES ({venta.Id}, N'Renovacion', {fechaPago}, {importe}, {venta.Moneda}, {inicioNuevo}, {venceNuevo}, {dias});");
        }

        // Los formularios HTML envian importes como texto (por ejemplo 3.50).
        // Convertir con InvariantCulture impide interpretar el punto como miles.
        private static bool LeerImporteRenovacion(string? texto, out decimal importe)
        {
            importe = 0m;
            string valor = (texto ?? "").Trim().Replace(',', '.');
            if (!System.Text.RegularExpressions.Regex.IsMatch(
                    valor, @"^\d{1,12}(\.\d{1,2})?$",
                    System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                return false;

            return decimal.TryParse(valor, NumberStyles.AllowDecimalPoint,
                       CultureInfo.InvariantCulture, out importe)
                   && importe > 0m && importe <= 999999999999m;
        }

        // Confirma el cobro y, si se solicita, renueva la misma venta en una sola transacción.
        public async Task<IActionResult> OnPostCobrarYRenovarAsync(
            int id, int dias, string? importe, string? buscar, string? estado, string? plataforma)
        {
            IActionResult Volver(string mensaje, bool correcto = false)
            {
                TempData[correcto ? "HvOk" : "HvError"] = mensaje;
                return RedirectToPage(new { buscar, estado, plataforma });
            }

            if (id <= 0 || dias < 1 || dias > 365 ||
                !LeerImporteRenovacion(importe, out decimal importeValor))
                return Volver("Indica entre 1 y 365 días y un importe válido (ejemplo: 3.50).");

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.Id == id);
                if (venta == null || venta.Estado != "Activa" ||
                    (venta.FechaVencimiento.Date < DateTime.Today && !await ReservaVigenteAsync(id)))
                {
                    await tx.RollbackAsync();
                    return Volver("La venta ya venció o no está activa. Marca el cobro por separado y registra una nueva venta, validando el cupo.");
                }

                // Evita renovar un perfil ocupado por otra venta incluso durante el periodo de gracia.
                if (await _db.Ventas.AsNoTracking().AnyAsync(x => x.Id != id &&
                    x.CuentaStreamingId == venta.CuentaStreamingId && x.Perfil == venta.Perfil &&
                    x.Estado == "Activa" && x.FechaVencimiento.Date >= DateTime.Today &&
                    x.FechaInicio.Date <= venta.FechaVencimiento.Date.AddDays(dias)))
                {
                    await tx.RollbackAsync();
                    return Volver("No se pudo renovar: el perfil ya está ocupado por otra venta.");
                }

                DateTime inicioNuevo = venta.FechaVencimiento.Date;
                DateTime nuevoVence = inicioNuevo.AddDays(dias);
                if (dias > 3650 || importeValor > 9999999999999999m)
                {
                    await tx.RollbackAsync();
                    return Volver("El nuevo plazo o importe supera el límite permitido.");
                }

                // Si ya se cobró, no se permite contabilizar dos veces la misma promesa.
                int segActualizados = await _db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE dbo.SeguimientosCobro
SET Estado=N'Cobrado', ImportePendiente=0, FechaActualizacion=SYSDATETIME()
WHERE VentaId={id} AND Estado=N'Pendiente'");
                if (segActualizados != 1)
                {
                    await tx.RollbackAsync();
                    return Volver("No hay un recordatorio pendiente. No se realizó ninguna renovación ni cobro.");
                }

                string nota = $"Renovación cobrada {DateTime.Now:dd/MM/yyyy}: +{dias} días, +{(venta.Moneda == "USD" ? "US$" : "S/")} {importeValor:N2}.";
                string anterior = venta.Observacion ?? "";
                string combinado = string.IsNullOrWhiteSpace(anterior) ? nota : anterior + " | " + nota;
                venta.Observacion = combinado.Length <= 500 ? combinado : nota;
                await RegistrarCobroRenovacionAsync(venta, decimal.Round(importeValor, 2), DateTime.Today,
                    inicioNuevo, nuevoVence, dias);
                venta.FechaInicio = inicioNuevo;
                venta.FechaVencimiento = nuevoVence;
                venta.Precio = decimal.Round(importeValor, 2, MidpointRounding.AwayFromZero);
                venta.NoRenovar = false;

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return Volver($"Cobro confirmado y renovación aplicada. Nuevo vencimiento: {nuevoVence:dd/MM/yyyy}.", true);
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                return Volver("No se completó la operación. Se conservaron el cobro y la venta sin cambios; revisa antes de repetir.");
            }
        }

        private async Task<bool> ReservaVigenteAsync(int id)
        {
            return await _db.Database.SqlQueryRaw<int>(@"
SELECT CAST(CASE WHEN EXISTS (
  SELECT 1 FROM dbo.SeguimientosCobro
  WHERE VentaId=@id AND Estado=N'Pendiente' AND ReservarPerfil=1
    AND FechaPrometida >= CAST(GETDATE() AS date)
) THEN 1 ELSE 0 END AS int) AS Value",
                new SqlParameter("@id", id)).SingleAsync() == 1;
        }

        // Eliminacion definitiva, solicitada explicitamente por el administrador.
        // Elimina la venta y sus dependencias conocidas en una sola transaccion.
        // Si existe otra dependencia inesperada, revierte la operacion completa.
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OnPostEliminarAsync(
            int id, string? confirmacion, string? buscar, string? estado, string? plataforma)
        {
            IActionResult Volver(string mensaje, bool ok = false)
            {
                TempData[ok ? "HvOk" : "HvError"] = mensaje;
                return RedirectToPage(new { buscar, estado, plataforma });
            }

            if (id <= 0 || confirmacion != "ELIMINAR")
                return Volver("Para eliminar definitivamente debes escribir ELIMINAR.");

            await using var transaccion = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.Id == id);
                if (venta == null)
                {
                    await transaccion.RollbackAsync();
                    return Volver("La venta ya no existe.");
                }

                // Solo registros vinculados al Id solicitado: NO se borran
                // la cuenta streaming ni el cliente.
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $@"DELETE FROM dbo.SeguimientosCobro WHERE VentaId = {id}");
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $@"DELETE FROM dbo.CobrosVenta WHERE VentaId = {id}");

                _db.Ventas.Remove(venta);
                await _db.SaveChangesAsync();
                await transaccion.CommitAsync();

                return Volver("Venta, cobros y seguimientos eliminados definitivamente. Los totales se recalcularan al actualizar.", true);
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is SqlException)
            {
                await transaccion.RollbackAsync();
                return Volver("La venta tiene otra informacion relacionada o se produjo un error de SQL. No se elimino ningun dato.");
            }
        }

        public async Task<IActionResult> OnPostNoRenovarAsync(int id, bool valor, string? buscar, string? estado, string? plataforma)
        {
            var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.Id == id);
            if (venta == null) TempData["HvError"] = "No se encontró la venta.";
            else if (venta.Estado != "Activa") TempData["HvError"] = "Solo se puede cambiar la renovación de una venta activa.";
            else {
                venta.NoRenovar = valor;
                await _db.SaveChangesAsync();
                TempData["HvOk"] = valor ? "La venta quedó marcada como No renovar. Mantiene su cupo hasta vencer." : "Se quitó la marca No renovar.";
            }
            return RedirectToPage(new { buscar, estado, plataforma });
        }

        public async Task<IActionResult> OnPostRenovarAsync(int id, int dias, string? importe, string? buscar, string? estado, string? plataforma, DateTime? fechaPago = null, bool confirmarPagoNuevo = false)
        {
            if (!confirmarPagoNuevo) {
                TempData["HvError"] = "Confirma expresamente que este pago es nuevo y no fue registrado antes.";
                return RedirectToPage(new { buscar, estado, plataforma });
            }
            if (dias < 1 || dias > 365 || !LeerImporteRenovacion(importe, out decimal importeValor)) {
                TempData["HvError"] = "Ingresa entre 1 y 365 días y un importe válido (ejemplo: 3.50).";
                return RedirectToPage(new { buscar, estado, plataforma });
            }
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try {
                var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.Id == id);
                if (venta == null || venta.Estado != "Activa" ||
                    (venta.FechaVencimiento.Date < DateTime.Today && !await ReservaVigenteAsync(id))) {
                    TempData["HvError"] = "La venta venció y no tiene una reserva vigente. Registra una venta nueva validando el cupo.";
                    await tx.RollbackAsync();
                    return RedirectToPage(new { buscar, estado, plataforma });
                }
                DateTime inicioNuevo = venta.FechaVencimiento.Date;
                DateTime nuevoVence = inicioNuevo.AddDays(dias);
                if (await _db.Ventas.AsNoTracking().AnyAsync(x => x.Id != id &&
                    x.CuentaStreamingId == venta.CuentaStreamingId && x.Perfil == venta.Perfil &&
                    x.Estado == "Activa" && x.FechaVencimiento.Date >= DateTime.Today &&
                    x.FechaInicio.Date <= nuevoVence.Date)) {
                    TempData["HvError"] = "Este perfil está ocupado por otra venta; no se renovó.";
                    await tx.RollbackAsync();
                    return RedirectToPage(new { buscar, estado, plataforma });
                }
                if (dias > 3650 || importeValor > 9999999999999999m) {
                    TempData["HvError"] = "El periodo o el importe acumulado supera el límite permitido.";
                    await tx.RollbackAsync();
                    return RedirectToPage(new { buscar, estado, plataforma });
                }
                // Renovar amplía la venta actual: no ocupa un segundo perfil.
                // Se conserva una nota breve de la operación en Observacion.
                DateTime pagoReal = fechaPago?.Date ?? DateTime.Today;
                if (pagoReal.Year < 2020 || pagoReal.Date > DateTime.Today) {
                    TempData["HvError"] = "La fecha de pago no puede ser futura.";
                    await tx.RollbackAsync(); return RedirectToPage(new { buscar, estado, plataforma });
                }
                // Un pago ya cobrado no puede reutilizarse inmediatamente como nueva renovacion.
                // Se combina la confirmacion expresa del formulario con un control de servidor.
                int repetidos = await _db.Database.SqlQueryRaw<int>(@"
SELECT CAST(COUNT(*) AS int) AS Value
FROM dbo.CobrosVenta WITH (UPDLOCK, HOLDLOCK)
WHERE VentaId = @ventaId AND Tipo = N'Renovacion'
  AND CAST(FechaCobro AS date) = @fechaPago
  AND Importe = @importe
  AND FechaRegistro >= DATEADD(minute, -10, SYSDATETIME())",
                    new SqlParameter("@ventaId", id),
                    new SqlParameter("@fechaPago", pagoReal),
                    new SqlParameter("@importe", decimal.Round(importeValor, 2))).SingleAsync();
                if (repetidos > 0) {
                    TempData["HvError"] = "Ya se registro hace pocos minutos un cobro de igual importe y fecha. Verifica el historial antes de intentar otra renovacion.";
                    await tx.RollbackAsync();
                    return RedirectToPage(new { buscar, estado, plataforma });
                }
                // No aceptar importes distintos al seguimiento pendiente sin aclararlos antes.
                var pendiente = await _db.Database.SqlQueryRaw<decimal>(@"
SELECT CAST(ISNULL((SELECT TOP (1) ImportePendiente
FROM dbo.SeguimientosCobro WHERE VentaId=@id AND Estado=N'Pendiente'), -1) AS decimal(18,2)) AS Value",
                    new SqlParameter("@id", id)).SingleAsync();
                if (pendiente >= 0 && pendiente != decimal.Round(importeValor, 2)) {
                    TempData["HvError"] = "El importe recibido difiere del recordatorio pendiente. Corrige el seguimiento antes de cobrar y renovar.";
                    await tx.RollbackAsync();
                    return RedirectToPage(new { buscar, estado, plataforma });
                }
                string nota = $"Renovación cobrada {pagoReal:dd/MM/yyyy}: +{dias} días, +{(venta.Moneda == "USD" ? "US$" : "S/")} {importeValor:N2}.";
                string anterior = venta.Observacion ?? "";
                string combinado = string.IsNullOrWhiteSpace(anterior) ? nota : anterior + " | " + nota;
                venta.Observacion = combinado.Length <= 500 ? combinado : nota;
                await RegistrarCobroRenovacionAsync(venta, decimal.Round(importeValor, 2), pagoReal,
                    inicioNuevo, nuevoVence, dias);
                venta.FechaInicio = inicioNuevo;
                venta.FechaVencimiento = nuevoVence;
                venta.Precio = Math.Round(importeValor, 2, MidpointRounding.AwayFromZero);
                venta.NoRenovar = false;
                await _db.SaveChangesAsync();
                await _db.Database.ExecuteSqlInterpolatedAsync($@"UPDATE dbo.SeguimientosCobro
                  SET Estado=N'Cobrado', ImportePendiente=0, FechaActualizacion=SYSDATETIME()
                  WHERE VentaId={id} AND Estado=N'Pendiente'");
                await tx.CommitAsync();
                TempData["HvOk"] = "Renovación registrada. Se registraron los días y el precio del nuevo período sin acumularlos.";
            } catch (Exception) {
                await tx.RollbackAsync();
                TempData["HvError"] = "No se pudo renovar. Revisa la operación antes de intentar nuevamente.";
            }
            return RedirectToPage(new { buscar, estado, plataforma });
        }
        // Actualiza una venta existente. No crea otra ni consume un cupo adicional.
        public async Task<IActionResult> OnPostEditarAsync(
            int id, int clienteId, int cuentaStreamingId, string? perfil,
            string? pin, string moneda, string precioTexto, DateTime fechaInicio,
            DateTime fechaVencimiento, string? observacion, string? buscar, string? estado, string? plataforma)
        {
            IActionResult Volver(string error) {
                TempData["HvError"] = error;
                return RedirectToPage(new { buscar, estado, plataforma });
            }

            perfil = (perfil ?? "").Trim();
            pin = (pin ?? "").Trim();
            observacion = (observacion ?? "").Trim();
            precioTexto = (precioTexto ?? "").Trim();

            // Precio enviado con punto decimal, independientemente del idioma del servidor.
            if (!System.Text.RegularExpressions.Regex.IsMatch(precioTexto, @"^\d{1,12}(\.\d{1,2})?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant) ||
                !decimal.TryParse(precioTexto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var precio) ||
                precio <= 0)
                return Volver("El precio no es válido. Ejemplo correcto: 10.50.");

            if (id <= 0 || clienteId <= 0 || cuentaStreamingId <= 0 ||
                (moneda != "PEN" && moneda != "USD") || perfil.Length > 100 ||
                pin.Length > 30 || observacion.Length > 500)
                return Volver("Revisa cliente, cuenta, moneda, perfil, PIN y observación.");
            if (fechaInicio == default || fechaVencimiento.Date <= fechaInicio.Date ||
                (fechaVencimiento.Date - fechaInicio.Date).TotalDays > 3650)
                return Volver("Las fechas no son válidas (máximo 3650 días).");

            await using var transaccion = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var venta = await _db.Ventas.FirstOrDefaultAsync(v => v.Id == id);
                if (venta == null || venta.Estado != "Activa" || venta.FechaVencimiento.Date < DateTime.Today)
                {
                    await transaccion.RollbackAsync();
                    return Volver("Solo se pueden editar ventas activas y vigentes.");
                }
                if (!await _db.Clientes.AnyAsync(c => c.Id == clienteId))
                {
                    await transaccion.RollbackAsync();
                    return Volver("El cliente seleccionado no existe.");
                }
                var cuenta = await _db.CuentasStreaming.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cuentaStreamingId);
                if (cuenta == null || cuenta.Estado != "Activa")
                {
                    await transaccion.RollbackAsync();
                    return Volver("La cuenta seleccionada no existe o no está activa.");
                }
                int capacidad = 0;
                if (cuenta.TipoCuenta == "Cuenta completa") capacidad = 1;
                else if (cuenta.TipoCuenta == "Perfil")
                {
                    if (string.Equals(cuenta.Plan, "Premium", StringComparison.OrdinalIgnoreCase)) capacidad = 5;
                    else if (string.Equals(cuenta.Plan, "Standard", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(cuenta.Plan, "Estándar", StringComparison.OrdinalIgnoreCase)) capacidad = 3;
                    if (perfil.Length == 0)
                    {
                        await transaccion.RollbackAsync();
                        return Volver("Debes escribir un nombre de perfil para esa cuenta.");
                    }
                }
                if (capacidad == 0)
                {
                    await transaccion.RollbackAsync();
                    return Volver("Esta cuenta no tiene un plan compatible con la capacidad configurada.");
                }

                // Se excluye la venta actual. Solo se cuentan reservas que coinciden en fechas.
                DateTime desde = fechaInicio.Date < DateTime.Today ? DateTime.Today : fechaInicio.Date;
                var ocupaciones = await _db.Ventas.AsNoTracking()
                    .Where(v => v.Id != id && v.CuentaStreamingId == cuentaStreamingId &&
                                v.Estado == "Activa" && v.FechaVencimiento >= desde &&
                                v.FechaInicio <= fechaVencimiento.Date)
                    .Select(v => v.Perfil)
                    .ToListAsync();
                if (ocupaciones.Count >= capacidad)
                {
                    await transaccion.RollbackAsync();
                    return Volver("La cuenta elegida no tiene cupos disponibles para esas fechas.");
                }
                if (cuenta.TipoCuenta == "Perfil" && ocupaciones.Any(p =>
                    string.Equals((p ?? "").Trim(), perfil, StringComparison.OrdinalIgnoreCase)))
                {
                    await transaccion.RollbackAsync();
                    return Volver("Ese nombre de perfil ya está ocupado en la cuenta seleccionada.");
                }

                venta.ClienteId = clienteId;
                venta.CuentaStreamingId = cuentaStreamingId;
                venta.Perfil = cuenta.TipoCuenta == "Perfil" ? perfil : "";
                venta.Pin = cuenta.TipoCuenta == "Perfil" ? pin : "";
                venta.Moneda = moneda;
                venta.Precio = decimal.Round(precio, 2, MidpointRounding.AwayFromZero);
                venta.FechaInicio = fechaInicio.Date;
                venta.FechaVencimiento = fechaVencimiento.Date;
                venta.Observacion = observacion;
                // No alterar Devolucion, NoRenovar, Estado ni FechaRegistro.
                await _db.SaveChangesAsync();
                await transaccion.CommitAsync();
                TempData["HvOk"] = "Venta actualizada correctamente y disponibilidad validada.";
                return RedirectToPage(new { buscar, estado, plataforma });
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is Microsoft.Data.SqlClient.SqlException)
            {
                await transaccion.RollbackAsync();
                return Volver("No se pudo actualizar la venta. Vuelve a comprobar la disponibilidad.");
            }
        }

    }
}
