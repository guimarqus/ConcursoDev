using ConcursoDev.Models;
using Microsoft.EntityFrameworkCore;

namespace ConcursoDev.Data;

public sealed class ConcursosDb(DbContextOptions<ConcursosDb> options) : DbContext(options)
{
    public DbSet<Concurso> Concursos => Set<Concurso>();
    public DbSet<Edital> Editais => Set<Edital>();
    public DbSet<HistoricoAtualizacao> Historico => Set<HistoricoAtualizacao>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Concurso>().HasIndex(x => x.Identidade).IsUnique();
        model.Entity<Concurso>().HasIndex(x => x.FonteChave).IsUnique();
        model.Entity<Edital>().HasIndex(x => new { x.ConcursoId, x.Hash }).IsUnique();
        model.Entity<Edital>().HasOne<Concurso>().WithMany().HasForeignKey(x => x.ConcursoId);
    }

    public void Preencher(Concurso concurso, DTOs.ConcursoDados dados)
    {
        Entry(concurso).CurrentValues.SetValues(dados);
        concurso.Orgao = dados.Orgao.Trim();
        concurso.Nome = dados.Nome.Trim();
        concurso.Cargo = dados.Cargo.Trim();
        concurso.Identidade = dados.Key();
        concurso.AtualizadoEm = DateTime.UtcNow;
    }
}
