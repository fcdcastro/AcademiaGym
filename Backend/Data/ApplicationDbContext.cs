using Microsoft.EntityFrameworkCore;
using Backend.Models;

namespace Backend.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) {}

    public DbSet<Aluno> Alunos { get; set; }
    public DbSet<Plano> Planos { get; set; }
    public DbSet<Pagamento> Pagamentos { get; set; }
    public DbSet<Usuario> Usuarios { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Email do usuário deve ser único
        modelBuilder.Entity<Usuario>()
            .HasIndex(u => u.Email)
            .IsUnique();

        // Relacionamento Aluno -> Plano
        modelBuilder.Entity<Aluno>()
            .HasOne(a => a.Plano)
            .WithMany(p => p.Alunos)
            .HasForeignKey(a => a.PlanoId)
            .OnDelete(DeleteBehavior.Restrict);

        // Relacionamento Pagamento -> Aluno
        modelBuilder.Entity<Pagamento>()
            .HasOne(p => p.Aluno)
            .WithMany()
            .HasForeignKey(p => p.AlunoId)
            .OnDelete(DeleteBehavior.Restrict);

        // Relacionamento Pagamento -> Plano
        modelBuilder.Entity<Pagamento>()
            .HasOne(p => p.Plano)
            .WithMany()
            .HasForeignKey(p => p.PlanoId)
            .OnDelete(DeleteBehavior.Restrict);

        // Precisão para valores monetários
        modelBuilder.Entity<Pagamento>()
            .Property(p => p.Valor)
            .HasColumnType("decimal(10,2)");

        modelBuilder.Entity<Plano>()
            .Property(p => p.ValorMensal)
            .HasColumnType("decimal(10,2)");
    }
}
