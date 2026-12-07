using ConcursoDev.Data;
using ConcursoDev.DTOs;
using ConcursoDev.Models;
using ConcursoDev.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConcursoDev.Controllers;

[ApiController, Route("api/concursos")]
public sealed class ConcursosController(ConcursosDb db, Atualizacao atualizacao, AnaliseEdital analise) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar(Situacao? situacao, string? orgao, string? cargo,
        string? localizacao, string? busca, bool favorito = false)
    {
        var query = db.Concursos.AsNoTracking().AsQueryable();
        if (favorito) query = query.Where(c => c.Favorito);
        if (situacao is not null) query = query.Where(c => c.Situacao == situacao);
        var rows = await query.OrderByDescending(c => c.AtualizadoEm).ToListAsync();
        return Ok(rows.Where(c => Match(c.Orgao, orgao) && Match(c.Cargo, cargo) &&
            Match(c.Localizacao, localizacao) && Match($"{c.Orgao} {c.Nome} {c.Cargo} {c.Localizacao}", busca)));
    }

    private static bool Match(string? value, string? filter) =>
        ConcursoDados.Normalize(value ?? "").Contains(ConcursoDados.Normalize(filter ?? ""), StringComparison.Ordinal);

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obter(int id)
    {
        var concurso = await db.Concursos.FindAsync(id);
        if (concurso is null) return NotFound();
        var editais = await db.Editais.Where(e => e.ConcursoId == id).OrderByDescending(e => e.Id)
            .Select(e => new { e.Nome, e.Url, e.DataAnalise, e.DataPublicacao, e.Resumo, e.ConteudoProgramatico }).ToListAsync();
        return Ok(new { concurso, editais });
    }

    [HttpPost]
    public Task<IActionResult> Criar(ConcursoDados dados) => Salvar(null, dados);

    [HttpPut("{id:int}")]
    public Task<IActionResult> Editar(int id, ConcursoDados dados) => Salvar(id, dados);

    private async Task<IActionResult> Salvar(int? id, ConcursoDados dados)
    {
        var concurso = id is null ? new Concurso { CriadoEm = DateTime.UtcNow } : await db.Concursos.FindAsync(id);
        if (concurso is null) return NotFound();
        var chave = dados.Key();
        if (await db.Concursos.AnyAsync(c => c.Identidade == chave && c.Id != id))
            return Conflict(new { message = "Este concurso e cargo já estão cadastrados." });

        if (id is null) db.Concursos.Add(concurso);
        db.Preencher(concurso, dados);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            return Conflict(new { message = "Este concurso e cargo já estão cadastrados." });
        }
        return id is null ? CreatedAtAction(nameof(Obter), new { concurso.Id }, concurso) : Ok(concurso);
    }

    [HttpPatch("{id:int}/favorito")]
    public async Task<IActionResult> Favoritar(int id, FavoritoDados dados)
    {
        var concurso = await db.Concursos.FindAsync(id);
        if (concurso is null) return NotFound();
        concurso.Favorito = dados.Favorito;
        await db.SaveChangesAsync();
        return Ok(new { concurso.Favorito });
    }

    [HttpPost("atualizar")]
    public async Task<IActionResult> Atualizar(IHostApplicationLifetime lifetime) =>
        Ok(await atualizacao.Executar(null, lifetime.ApplicationStopping));

    [HttpPost("{id:int}/analisar-edital")]
    [RequestSizeLimit(DownloadPublico.LimitePdf + 65536)]
    public async Task<IActionResult> Analisar(int id, [FromForm] IFormFile? arquivo, [FromForm] string? url,
        CancellationToken ct)
    {
        var concurso = await db.Concursos.FindAsync([id], ct);
        if (concurso is null) return NotFound();
        try { return Ok(new { message = await analise.Executar(concurso, arquivo, url, ct) }); }
        catch (InvalidDataException ex) { return BadRequest(new { message = ex.Message }); }
        catch (HttpRequestException ex)
        {
            return StatusCode(502, new { message = $"Falha ao acessar o PDF ou a OpenAI. {ex.Message}" });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return StatusCode(504, new { message = "A fonte levou tempo demais para responder." });
        }
    }
}

[ApiController]
public sealed class DashboardController(ConcursosDb db) : ControllerBase
{
    [HttpGet("api/dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var concursos = db.Concursos;
        return Ok(new
        {
            total = await concursos.CountAsync(),
            abertas = await concursos.CountAsync(c => c.Situacao == Situacao.InscricoesAbertas),
            previstos = await concursos.CountAsync(c => c.Situacao == Situacao.Previsto),
            editais = await concursos.CountAsync(c => c.Situacao == Situacao.EditalPublicado || c.UrlEdital != null && c.UrlEdital != ""),
            ultimaAtualizacao = await db.Historico.OrderByDescending(h => h.Id).FirstOrDefaultAsync()
        });
    }

    [HttpGet("api/historico")]
    public async Task<IActionResult> Historico() =>
        Ok(await db.Historico.AsNoTracking().OrderByDescending(h => h.Id).Take(100).ToListAsync());
}
