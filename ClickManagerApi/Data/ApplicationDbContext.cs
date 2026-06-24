using ClickManagerApi.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClickManagerApi.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options) { }

    // ── DbSets ────────────────────────────────────────────────
    public DbSet<Fotografo>       Fotografos       { get; set; }
    public DbSet<Cliente>         Clientes         { get; set; }
    public DbSet<Disponibilidade> Disponibilidades { get; set; }
    public DbSet<Ensaio>          Ensaios          { get; set; }
    public DbSet<Contrato>        Contratos        { get; set; }
    public DbSet<Pagamento>       Pagamentos       { get; set; }
    public DbSet<ImagemGaleria>   ImagensGaleria   { get; set; }
    public DbSet<ImagemPortfolio> ImagensPortfolio { get; set; }
    public DbSet<Lead>            Leads            { get; set; }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // ── Fotografo ────────────────────────────────────────
        mb.Entity<Fotografo>(e =>
        {
            e.HasIndex(f => f.Email).IsUnique();
        });

        // ── Disponibilidade ──────────────────────────────────
        mb.Entity<Disponibilidade>(e =>
        {
            e.HasOne(d => d.Fotografo)
             .WithMany(f => f.Disponibilidades)
             .HasForeignKey(d => d.FotografoId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── Cliente ──────────────────────────────────────────
        mb.Entity<Cliente>(e =>
        {
            e.HasOne(c => c.Fotografo)
             .WithMany(f => f.Clientes)
             .HasForeignKey(c => c.FotografoId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasQueryFilter(c => !c.IsDeleted);
        });

        // ── Ensaio ───────────────────────────────────────────
        mb.Entity<Ensaio>(e =>
        {
            e.HasOne(en => en.Fotografo)
             .WithMany(f => f.Ensaios)
             .HasForeignKey(en => en.FotografoId)
             .OnDelete(DeleteBehavior.NoAction);   // evita múltiplos cascade paths

            e.HasOne(en => en.Cliente)
             .WithMany(c => c.Ensaios)
             .HasForeignKey(en => en.ClienteId)
             .OnDelete(DeleteBehavior.NoAction);

            e.HasIndex(en => en.DataHora);
            e.HasIndex(en => en.FotografoId);
            e.HasQueryFilter(en => !en.IsDeleted);
        });

        // ── Contrato ─────────────────────────────────────────
        mb.Entity<Contrato>(e =>
        {
            e.HasOne(ct => ct.Ensaio)
             .WithOne(en => en.Contrato)
             .HasForeignKey<Contrato>(ct => ct.EnsaioId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(ct => ct.Numero).IsUnique();
        });

        // ── Pagamento ────────────────────────────────────────
        mb.Entity<Pagamento>(e =>
        {
            e.HasOne(p => p.Ensaio)
             .WithMany(en => en.Pagamentos)
             .HasForeignKey(p => p.EnsaioId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── ImagemGaleria ────────────────────────────────────
        mb.Entity<ImagemGaleria>(e =>
        {
            e.HasOne(ig => ig.Ensaio)
             .WithMany(en => en.ImagensGaleria)
             .HasForeignKey(ig => ig.EnsaioId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── ImagemPortfolio ──────────────────────────────────
        mb.Entity<ImagemPortfolio>(e =>
        {
            e.HasOne(ip => ip.Fotografo)
             .WithMany(f => f.Portfolio)
             .HasForeignKey(ip => ip.FotografoId)
             .OnDelete(DeleteBehavior.Cascade);
        });

    }
}
