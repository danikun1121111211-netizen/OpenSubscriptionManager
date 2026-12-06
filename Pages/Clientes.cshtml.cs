
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StreamingWeb.Data;
using System.ComponentModel.DataAnnotations;

namespace StreamingWeb.Pages
{
    [Authorize(Roles = "Administrador")]
    public class ClientesModel : PageModel
    {
        private readonly ApplicationDbContext _db;

        public ClientesModel(ApplicationDbContext db)
        {
            _db = db;
        }

        public class ClienteFormulario
        {
            public int Id { get; set; }

            [Required(ErrorMessage = "El nombre es obligatorio.")]
            [StringLength(150)]
            public string Nombre { get; set; } = "";

            [StringLength(25)]
            public string? Numero { get; set; }

            [StringLength(100)]
            public string? Telegram { get; set; }
        }

        [BindProperty]
        public ClienteFormulario Datos { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public string? Buscar { get; set; }

        public List<Cliente> ListaClientes { get; set; } = new();

        public int TotalClientes { get; set; }
        public int ConNumero { get; set; }
        public int ConTelegram { get; set; }

        public string Mensaje { get; set; } = "";
        public bool MostrarFormulario { get; set; }

        private async Task CargarClientesAsync()
        {
            var consulta = _db.Clientes.AsNoTracking();

            TotalClientes = await consulta.CountAsync();

            ConNumero = await consulta.CountAsync(x =>
                x.Numero != null && x.Numero != "");

            ConTelegram = await consulta.CountAsync(x =>
                x.Telegram != null && x.Telegram != "");

            if (!string.IsNullOrWhiteSpace(Buscar))
            {
                string texto = Buscar.Trim();

                consulta = consulta.Where(x =>
                    x.Nombre.Contains(texto) ||
                    (x.Numero != null && x.Numero.Contains(texto)) ||
                    (x.Telegram != null && x.Telegram.Contains(texto)));
            }

            ListaClientes = await consulta
                .OrderBy(x => x.Nombre)
                .ToListAsync();
        }

        public async Task OnGetAsync()
        {
            await CargarClientesAsync();
        }

        // Compara WhatsApp aunque se escriba con espacios, guiones o +51.
        private static string NormalizarWhatsApp(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return "";
            string digitos = new string(valor.Where(char.IsDigit).ToArray());
            if (digitos.Length == 11 && digitos.StartsWith("51"))
                digitos = digitos.Substring(2);
            return digitos;
        }

        // @Usuario y usuario representan la misma cuenta de Telegram.
        private static string NormalizarTelegram(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return "";
            string usuario = valor.Trim();
            if (usuario.StartsWith("@")) usuario = usuario.Substring(1);
            return usuario.ToLowerInvariant();
        }

        public async Task<IActionResult> OnPostGuardarAsync()
        {
            Datos.Nombre = (Datos.Nombre ?? "").Trim();
            Datos.Numero = Datos.Numero?.Trim();
            Datos.Telegram = Datos.Telegram?.Trim();

            if (string.IsNullOrWhiteSpace(Datos.Nombre))
            {
                ModelState.AddModelError(
                    "Datos.Nombre",
                    "El nombre es obligatorio.");
            }

            if (string.IsNullOrWhiteSpace(Datos.Numero) &&
                string.IsNullOrWhiteSpace(Datos.Telegram))
            {
                ModelState.AddModelError(
                    "Contacto",
                    "Ingrese un número de WhatsApp o Telegram.");
            }

            // Validar contactos duplicados sin bloquear la edición del propio cliente.
            string whatsappNuevo = NormalizarWhatsApp(Datos.Numero);
            string telegramNuevo = NormalizarTelegram(Datos.Telegram);

            if (whatsappNuevo.Length > 0 || telegramNuevo.Length > 0)
            {
                var otrosClientes = await _db.Clientes.AsNoTracking()
                    .Where(c => c.Id != Datos.Id)
                    .Select(c => new { c.Nombre, c.Numero, c.Telegram })
                    .ToListAsync();

                if (whatsappNuevo.Length > 0)
                {
                    var repetido = otrosClientes.FirstOrDefault(c =>
                        NormalizarWhatsApp(c.Numero) == whatsappNuevo);
                    if (repetido != null)
                        ModelState.AddModelError("Datos.Numero",
                            $"El WhatsApp ya está registrado para el cliente {repetido.Nombre}.");
                }

                if (telegramNuevo.Length > 0)
                {
                    var repetido = otrosClientes.FirstOrDefault(c =>
                        NormalizarTelegram(c.Telegram) == telegramNuevo);
                    if (repetido != null)
                        ModelState.AddModelError("Datos.Telegram",
                            $"El Telegram ya está registrado para el cliente {repetido.Nombre}.");
                }
            }

            if (!ModelState.IsValid)
            {
                Mensaje = string.Join(" ",
                    ModelState.Values
                        .SelectMany(x => x.Errors)
                        .Select(x => x.ErrorMessage)
                        .Distinct());

                MostrarFormulario = true;

                await CargarClientesAsync();
                return Page();
            }

            if (Datos.Id == 0)
            {
                Cliente nuevo = new Cliente
                {
                    Nombre = Datos.Nombre,
                    Numero = string.IsNullOrWhiteSpace(Datos.Numero)
                        ? null : Datos.Numero,
                    Telegram = string.IsNullOrWhiteSpace(Datos.Telegram)
                        ? null : Datos.Telegram,
                    FechaRegistro = DateTime.Now
                };

                _db.Clientes.Add(nuevo);
            }
            else
            {
                var cliente = await _db.Clientes
                    .FindAsync(Datos.Id);

                if (cliente == null)
                {
                    return NotFound();
                }

                cliente.Nombre = Datos.Nombre;

                cliente.Numero = string.IsNullOrWhiteSpace(Datos.Numero)
                    ? null : Datos.Numero;

                cliente.Telegram = string.IsNullOrWhiteSpace(Datos.Telegram)
                    ? null : Datos.Telegram;
            }

            await _db.SaveChangesAsync();

            TempData["Exito"] = "Cliente guardado correctamente.";

            return RedirectToPage("/Clientes");
        }

        public async Task<IActionResult> OnPostEliminarAsync(int id)
        {
            var cliente = await _db.Clientes.FindAsync(id);

            if (cliente == null)
            {
                return NotFound();
            }

            _db.Clientes.Remove(cliente);

            await _db.SaveChangesAsync();

            TempData["Exito"] = "Cliente eliminado correctamente.";

            return RedirectToPage("/Clientes");
        }
    }
}
