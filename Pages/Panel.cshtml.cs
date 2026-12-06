
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace StreamingWeb.Pages
{
    [Authorize(Roles = "Administrador")]
    public class PanelModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signIn;

        public PanelModel(SignInManager<IdentityUser> signIn)
        {
            _signIn = signIn;
        }

        public void OnGet()
        {
        }

        public async Task<IActionResult> OnPostSalirAsync()
        {
            await _signIn.SignOutAsync();

            return RedirectToPage("/Login");
        }
    }
}
