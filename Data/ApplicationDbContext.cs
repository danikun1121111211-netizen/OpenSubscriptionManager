
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace StreamingWeb.Data
{

    public class ApplicationDbContext
        : IdentityDbContext<IdentityUser, IdentityRole, string>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }


        public DbSet<PlataformaCatalogo> PlataformasCatalogo { get; set; }

        public DbSet<Cliente> Clientes { get; set; }
        public DbSet<CuentaStreaming> CuentasStreaming { get; set; }
        public DbSet<Venta> Ventas { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Cliente>()
                .ToTable(t => t.HasCheckConstraint(
                    "CK_Clientes_Contacto",
                    "NULLIF(LTRIM(RTRIM([Numero])), '') IS NOT NULL OR " +
                    "NULLIF(LTRIM(RTRIM([Telegram])), '') IS NOT NULL"));
        }
    }
}

