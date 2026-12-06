
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StreamingWeb.Data;
using System.ComponentModel.DataAnnotations;
using System.Net;

namespace StreamingWeb.Pages
{
    public class SetupAdminModel : PageModel
    {
        private readonly UserManager<IdentityUser> _users;
        private readonly RoleManager<IdentityRole> _roles;
        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;

        public SetupAdminModel(
            UserManager<IdentityUser> users,
            RoleManager<IdentityRole> roles,
            ApplicationDbContext db,
            IWebHostEnvironment env)
        {
            _users = users;
            _roles = roles;
            _db = db;
            _env = env;
        }

        [BindProperty]
        [Required]
        public string Password { get; set; } = "";

        [BindProperty]
        [Required]
        public string ConfirmPassword { get; set; } = "";

        public string Mensaje { get; set; } = "";

        private bool EsLocal()
        {
            var ip = HttpContext.Connection.RemoteIpAddress;

            return _env.IsDevelopment()
                && ip != null
                && IPAddress.IsLoopback(ip);
        }

        public async Task<IActionResult> OnGetAsync()
        {
            if (!EsLocal())
                return NotFound();

            if (await _db.Users.AnyAsync())
                return RedirectToPage("/Login");

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!EsLocal())
                return NotFound();

            if (await _db.Users.AnyAsync())
                return RedirectToPage("/Login");

            if (!ModelState.IsValid)
            {
                Mensaje = "Complete todos los campos.";
                return Page();
            }

            if (Password != ConfirmPassword)
            {
                Mensaje = "Las contraseñas no coinciden.";
                return Page();
            }

            if (!await _roles.RoleExistsAsync("Administrador"))
            {
                var resultadoRol = await _roles.CreateAsync(
                    new IdentityRole("Administrador"));

                if (!resultadoRol.Succeeded)
                {
                    Mensaje = "No se pudo crear el rol.";
                    return Page();
                }
            }

            var usuario = new IdentityUser
            {
                UserName = "admin"
            };

            var resultado = await _users.CreateAsync(
                usuario, Password);

            if (!resultado.Succeeded)
            {
                Mensaje = string.Join(" ",
                    resultado.Errors.Select(x => x.Description));
                return Page();
            }

            var asignacion = await _users.AddToRoleAsync(
                usuario, "Administrador");

            if (!asignacion.Succeeded)
            {
                Mensaje = "No se pudo asignar el rol.";
                return Page();
            }

            return RedirectToPage("/Login");
        }
    }
}

