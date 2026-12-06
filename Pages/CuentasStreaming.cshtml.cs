using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StreamingWeb.Data;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using System.Data;
using Microsoft.Data.SqlClient;

namespace StreamingWeb.Pages
{
    [Authorize(Roles = "Administrador")]
    public class CuentasStreamingModel : PageModel
    {
        private readonly ApplicationDbContext _db;
        private readonly IDataProtector _protector;
        private readonly IWebHostEnvironment _env;

        public CuentasStreamingModel(ApplicationDbContext db, IDataProtectionProvider provider, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
            _protector = provider.CreateProtector("StreamingWeb.CuentasStreaming.Claves.v1");


        }

        public static readonly string[] Plataformas =
        {
            "ChatGPT Plus", "Netflix", "Disney", "Prime Video", "HBO",
            "Movistar TV", "Paramount+", "Apple TV", "Cable GO", "DIRECTV GO",
            "Crunchyroll", "Universal", "Spotify", "Drive", "Deezer", "Tidal"
        };

        public static readonly Dictionary<string, string> Dominios = new()
        {
            ["ChatGPT Plus"] = "chatgpt.com",
            ["Netflix"] = "netflix.com",
            ["Disney"] = "disneyplus.com",
            ["Prime Video"] = "primevideo.com",
            ["HBO"] = "max.com",
            ["Movistar TV"] = "movistar.com.pe",
            ["Paramount+"] = "paramountplus.com",
            ["Apple TV"] = "tv.apple.com",
            ["DIRECTV GO"] = "directvgo.com",
            ["Crunchyroll"] = "crunchyroll.com",
            ["Spotify"] = "spotify.com",
            ["Drive"] = "drive.google.com",
            ["Deezer"] = "deezer.com",
            ["Tidal"] = "tidal.com"
        };

        public class FormularioCuenta
        {
            public int Id { get; set; }
            [Required(ErrorMessage = "Selecciona una plataforma.")]
            public string Plataforma { get; set; } = "";
            [Required(ErrorMessage = "Ingresa el correo o usuario.")]
            [StringLength(200)]
            public string Correo { get; set; } = "";
            public string? Clave { get; set; }
            [Required]
            public string TipoCuenta { get; set; } = "Cuenta completa";
            [Required]
            public string Plan { get; set; } = "Premium";
            [Required]
            public string Estado { get; set; } = "Activa";
            [DataType(DataType.Date)]
            public DateTime? FechaVencimiento { get; set; }
        }

        [BindProperty]
        public FormularioCuenta Datos { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public string? Buscar { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? PlataformaFiltro { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? EstadoFiltro { get; set; }

        [BindProperty(SupportsGet = true)]
        public int Pagina { get; set; } = 1;

        public List<PlataformaCatalogo> Catalogo { get; set; } = new();
        public string LogoDe(string nombre)
        {
            var item = Catalogo.FirstOrDefault(x => x.Nombre == nombre);
            if (item != null && !string.IsNullOrEmpty(item.LogoRuta)) return item.LogoRuta;
            if (nombre == "HBO") return "/img/plataformas/hbo.svg";
            if (nombre == "DIRECTV GO") return "/img/plataformas/directvgo.svg";
            return Dominios.TryGetValue(nombre, out var dominio)
                ? $"https://www.google.com/s2/favicons?domain={dominio}&sz=128" : "";
        }

        private async Task AsegurarCatalogoAsync()
        {
            var dbset = _db.Set<PlataformaCatalogo>();
            var existentes = await dbset.Select(p => p.Nombre).ToListAsync();
            var faltantes = Plataformas.Where(p => !existentes.Contains(p)).ToList();
            // No restablecer un nombre anterior si el usuario lo ha renombrado:
            // la lista inicial solo se carga cuando el catálogo está vacío.
            if (existentes.Count == 0)
            {
                foreach (var nombre in Plataformas)
                    dbset.Add(new PlataformaCatalogo { Nombre = nombre, LogoRuta = "" });
                await _db.SaveChangesAsync();
            }
        }

        public List<CuentaStreaming> Cuentas { get; set; } = new();
        public Dictionary<string, int> Totales { get; set; } = new();
        // Ventas activas y aún vigentes por cada cuenta.
        public Dictionary<int, int> PerfilesOcupados { get; set; } = new();

        public static int Capacidad(CuentaStreaming cuenta)
        {
            if (cuenta.TipoCuenta == "Cuenta completa") return 1;
            if (cuenta.Plan.Equals("Premium", StringComparison.OrdinalIgnoreCase)) return 5;
            if (cuenta.Plan.Equals("Standard", StringComparison.OrdinalIgnoreCase) ||
                cuenta.Plan.Equals("Estándar", StringComparison.OrdinalIgnoreCase)) return 3;
            return 0;
        }

        public int TotalCuentas { get; set; }
        public int Activas { get; set; }
        public int Suspendidas { get; set; }
        public int Filtradas { get; set; }
        public int TotalPaginas { get; set; }
        public bool MostrarFormulario { get; set; }
        public string Mensaje { get; set; } = "";

        private async Task CargarAsync()
        {
            await AsegurarCatalogoAsync();
            Catalogo = await _db.Set<PlataformaCatalogo>().AsNoTracking().OrderBy(p => p.Nombre).ToListAsync();
            var origen = _db.CuentasStreaming.AsNoTracking();
            TotalCuentas = await origen.CountAsync();
            Activas = await origen.CountAsync(c => c.Estado == "Activa");
            Suspendidas = await origen.CountAsync(c => c.Estado == "Suspendida");
            Totales = await origen.GroupBy(c => c.Plataforma)
                .Select(g => new { Plataforma = g.Key, Total = g.Count() })
                .ToDictionaryAsync(x => x.Plataforma, x => x.Total);

            // Un perfil se mantiene ocupado durante todo su día de vencimiento.
            // Se usa la misma regla que en Registrar venta.
            DateTime hoy = DateTime.Today;
            PerfilesOcupados = await _db.Ventas.AsNoTracking()
                .Where(v => v.Estado == "Activa" && v.FechaVencimiento >= hoy)
                .GroupBy(v => v.CuentaStreamingId)
                .Select(g => new { CuentaId = g.Key, Usados = g.Count() })
                .ToDictionaryAsync(x => x.CuentaId, x => x.Usados);

            // Sumar SOLO reservas de ventas ya vencidas para no duplicar el cupo
            // de una venta aún vigente. Una reserva pendiente cuenta hasta la
            // fecha prometida inclusive y deja de contar al marcarse Cobrado.
            await using (var conexionReservas = new SqlConnection(_db.Database.GetConnectionString()))
            {
                await conexionReservas.OpenAsync();
                await using var comandoReservas = new SqlCommand(@"
SELECT v.CuentaStreamingId, COUNT(DISTINCT v.Id)
FROM dbo.Ventas AS v
INNER JOIN dbo.SeguimientosCobro AS s ON s.VentaId = v.Id
WHERE v.Estado = N'Activa'
  AND v.FechaVencimiento < @hoy
  AND s.Estado = N'Pendiente'
  AND s.ReservarPerfil = 1
  AND s.FechaPrometida >= @hoy
GROUP BY v.CuentaStreamingId;", conexionReservas);
                comandoReservas.Parameters.Add("@hoy", SqlDbType.Date).Value = hoy;
                await using var lectorReservas = await comandoReservas.ExecuteReaderAsync();
                while (await lectorReservas.ReadAsync())
                {
                    int cuentaId = lectorReservas.GetInt32(0);
                    int reservados = lectorReservas.GetInt32(1);
                    PerfilesOcupados[cuentaId] = PerfilesOcupados.GetValueOrDefault(cuentaId, 0) + reservados;
                }
            }

            var consulta = origen;
            if (!string.IsNullOrWhiteSpace(Buscar))
            {
                var texto = Buscar.Trim();
                consulta = consulta.Where(c => c.Plataforma.Contains(texto) ||
                    c.Correo.Contains(texto) || c.Plan.Contains(texto) || c.TipoCuenta.Contains(texto));
            }

            if (!string.IsNullOrWhiteSpace(PlataformaFiltro) && Catalogo.Any(p => p.Nombre == PlataformaFiltro))
                consulta = consulta.Where(c => c.Plataforma == PlataformaFiltro);

            var candidatas = await consulta.OrderByDescending(c => c.Id).ToListAsync();
            if (EstadoFiltro is "Disponible" or "En uso" or "Suspendida")
            {
                candidatas = candidatas.Where(c =>
                {
                    int disponibles = Math.Max(0, Capacidad(c) - PerfilesOcupados.GetValueOrDefault(c.Id, 0));
                    string estado = c.Estado != "Activa" ? "Suspendida"
                        : disponibles > 0 ? "Disponible" : "En uso";
                    return estado == EstadoFiltro;
                }).ToList();
            }

            Filtradas = candidatas.Count;
            TotalPaginas = Math.Max(1, (Filtradas + 7) / 8);
            Pagina = Math.Clamp(Pagina, 1, TotalPaginas);
            Cuentas = candidatas.Skip((Pagina - 1) * 8).Take(8).ToList();
        }

        public async Task OnGetAsync() => await CargarAsync();

        // Solo para administradores autenticados. Nunca enviar claves en el HTML inicial.
        public async Task<IActionResult> OnPostVerClaveAsync(int id)
        {
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";
            if (id <= 0) return BadRequest(new { ok = false, mensaje = "Cuenta no válida." });
            var cuenta = await _db.CuentasStreaming.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
            if (cuenta == null) return NotFound(new { ok = false, mensaje = "Cuenta no encontrada." });
            if (string.IsNullOrEmpty(cuenta.ClaveProtegida))
                return new JsonResult(new { ok = false, mensaje = "Esta cuenta no tiene una contraseña guardada." });
            try
            {
                var clave = _protector.Unprotect(cuenta.ClaveProtegida);
                return new JsonResult(new { ok = true, clave });
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                return new JsonResult(new { ok = false, mensaje =
                    "No se encontró la clave de cifrado original. Verifica las claves de Data Protection y el usuario de Windows que ejecuta el programa; no cambies esta contraseña todavía." });
            }
        }

        public async Task<IActionResult> OnPostGuardarAsync()
        {
            Datos.Correo = (Datos.Correo ?? "").Trim();
            await AsegurarCatalogoAsync();
            if (!await _db.Set<PlataformaCatalogo>().AnyAsync(p => p.Nombre == Datos.Plataforma))
                ModelState.AddModelError("Datos.Plataforma", "Plataforma no válida.");
            if (!new[] { "Standard", "Premium" }.Contains(Datos.Plan))
                ModelState.AddModelError("Datos.Plan", "Selecciona Standard o Premium.");
            if (!new[] { "Cuenta completa", "Perfil" }.Contains(Datos.TipoCuenta))
                ModelState.AddModelError("Datos.TipoCuenta", "Tipo de cuenta no válido.");
            if (!new[] { "Activa", "Suspendida" }.Contains(Datos.Estado))
                ModelState.AddModelError("Datos.Estado", "Estado no válido.");
            if (Datos.Id == 0 && string.IsNullOrWhiteSpace(Datos.Clave))
                ModelState.AddModelError("Datos.Clave", "La contraseña es obligatoria al registrar.");

            CuentaStreaming? cuenta = null;
            if (Datos.Id != 0)
            {
                cuenta = await _db.CuentasStreaming.FindAsync(Datos.Id);
                if (cuenta == null) return NotFound();
            }

            if (!ModelState.IsValid)
            {
                Mensaje = string.Join(" ", ModelState.Values
                    .SelectMany(x => x.Errors).Select(e => e.ErrorMessage).Distinct());
                MostrarFormulario = true;
                await CargarAsync();
                return Page();
            }

            if (cuenta == null)
            {
                cuenta = new CuentaStreaming();
                _db.CuentasStreaming.Add(cuenta);
            }

            cuenta.Plataforma = Datos.Plataforma;
            cuenta.Correo = Datos.Correo;
            cuenta.TipoCuenta = Datos.TipoCuenta;
            cuenta.Plan = Datos.Plan;
            cuenta.Estado = Datos.Estado;
            cuenta.FechaVencimiento = Datos.FechaVencimiento;
            if (!string.IsNullOrEmpty(Datos.Clave))
                cuenta.ClaveProtegida = _protector.Protect(Datos.Clave);

            await _db.SaveChangesAsync();
            TempData["Exito"] = "Cuenta guardada correctamente.";
            return RedirectToPage("/CuentasStreaming");
        }

        public async Task<IActionResult> OnPostEliminarAsync(int id)
        {
            var cuenta = await _db.CuentasStreaming.FindAsync(id);
            if (cuenta == null) return NotFound();
            _db.CuentasStreaming.Remove(cuenta);
            await _db.SaveChangesAsync();
            TempData["Exito"] = "Cuenta eliminada correctamente.";
            return RedirectToPage("/CuentasStreaming");
        }

        // Alta o edición de plataformas. La cuenta y sus ventas no se eliminan.
        public async Task<IActionResult> OnPostGuardarPlataformaAsync(int id, string nombre, IFormFile? imagen)
        {
            nombre = (nombre ?? "").Trim();
            if (nombre.Length < 2 || nombre.Length > 60)
            {
                TempData["ErrorPlataforma"] = "El nombre debe tener entre 2 y 60 caracteres.";
                return RedirectToPage();
            }
            await AsegurarCatalogoAsync();
            var dbset = _db.Set<PlataformaCatalogo>();
            var actual = id > 0 ? await dbset.FindAsync(id) : null;
            if (id > 0 && actual == null) return NotFound();
            if (await dbset.AnyAsync(p => p.Nombre == nombre && p.Id != id))
            {
                TempData["ErrorPlataforma"] = "Ya hay una plataforma con ese nombre.";
                return RedirectToPage();
            }
            if (imagen != null && (imagen.Length == 0 || imagen.Length > 2 * 1024 * 1024))
            {
                TempData["ErrorPlataforma"] = "La imagen debe pesar como máximo 2 MB.";
                return RedirectToPage();
            }

            string? rutaNueva = null;
            string? rutaFisica = null;
            if (imagen != null)
            {
                string extension = Path.GetExtension(imagen.FileName).ToLowerInvariant();
                if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp"))
                {
                    TempData["ErrorPlataforma"] = "Sube PNG, JPG o WEBP. No se admite SVG por seguridad.";
                    return RedirectToPage();
                }
                // Comprobar firma del archivo, no solo la extensión.
                byte[] cabecera = new byte[12];
                using (var stream = imagen.OpenReadStream())
                    await stream.ReadExactlyAsync(cabecera.AsMemory(0, (int)Math.Min(12, imagen.Length)));
                bool valida = extension switch
                {
                    ".png" => cabecera.Take(8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}),
                    ".jpg" or ".jpeg" => cabecera[0] == 255 && cabecera[1] == 216 && cabecera[2] == 255,
                    ".webp" => System.Text.Encoding.ASCII.GetString(cabecera,0,4)=="RIFF" && System.Text.Encoding.ASCII.GetString(cabecera,8,4)=="WEBP",
                    _ => false
                };
                if (!valida)
                {
                    TempData["ErrorPlataforma"] = "La imagen no tiene un formato válido.";
                    return RedirectToPage();
                }
                string folder = Path.Combine(_env.WebRootPath, "img", "plataformas-usuario");
                Directory.CreateDirectory(folder);
                string archivo = Guid.NewGuid().ToString("N") + extension;
                rutaFisica = Path.Combine(folder, archivo);
                await using (var salida = System.IO.File.Create(rutaFisica))
                    await imagen.CopyToAsync(salida);
                rutaNueva = "/img/plataformas-usuario/" + archivo;
            }

            string? rutaAnterior = actual?.LogoRuta;
            try
            {
                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                if (actual == null)
                {
                    actual = new PlataformaCatalogo { Nombre = nombre, LogoRuta = rutaNueva ?? "" };
                    dbset.Add(actual);
                }
                else
                {
                    var nombreViejo = actual.Nombre;
                    if (nombreViejo != nombre)
                    {
                        var cuentas = await _db.CuentasStreaming.Where(c => c.Plataforma == nombreViejo).ToListAsync();
                        foreach (var cuenta in cuentas) cuenta.Plataforma = nombre;
                    }
                    actual.Nombre = nombre;
                    if (rutaNueva != null) actual.LogoRuta = rutaNueva;
                }
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                TempData["Exito"] = "Plataforma guardada correctamente.";
                // No borrar logos antiguos automáticamente: pueden estar en caché.
            }
            catch (DbUpdateException)
            {
                if (rutaFisica != null && System.IO.File.Exists(rutaFisica)) System.IO.File.Delete(rutaFisica);
                TempData["ErrorPlataforma"] = "No se pudo guardar la plataforma. Revisa si el nombre ya existe.";
            }
            return RedirectToPage();
        }

    }
}
