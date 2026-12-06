
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StreamingWeb.Pages
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signIn;
        private readonly UserManager<IdentityUser> _users;

        public LoginModel(
            SignInManager<IdentityUser> signIn,
            UserManager<IdentityUser> users)
        {
            _signIn = signIn;
            _users = users;
        }

        [BindProperty]
        public string Usuario { get; set; } = "";

        [BindProperty]
        public string Clave { get; set; } = "";

        [BindProperty]
        public bool RecordarSesion { get; set; }

        public string Mensaje { get; set; } = "";

        public IActionResult OnGet()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToPage("/Panel");
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (string.IsNullOrWhiteSpace(Usuario) ||
                string.IsNullOrWhiteSpace(Clave))
            {
                Mensaje = "Ingrese su usuario y contraseña.";
                return Page();
            }

            var usuario = await _users.FindByNameAsync(Usuario);

            if (usuario == null)
            {
                Mensaje = "Usuario o contraseña incorrectos.";
                return Page();
            }

            var resultado = await _signIn.PasswordSignInAsync(
                usuario,
                Clave,
                RecordarSesion,
                lockoutOnFailure: true);

            if (resultado.IsLockedOut)
            {
                Mensaje = "Cuenta bloqueada temporalmente.";
                return Page();
            }

            if (resultado.Succeeded)
            {
                return RedirectToPage("/Panel");
            }

            Mensaje = "Usuario o contraseña incorrectos.";
            return Page();
        }
    }
}
