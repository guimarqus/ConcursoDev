using System.Security.Cryptography;
using ConcursoDev.Data;
using ConcursoDev.DTOs;
using ConcursoDev.Models;
using Microsoft.EntityFrameworkCore;

namespace ConcursoDev.Services;

public sealed class AnaliseEdital(ConcursosDb db, DownloadPublico download, OpenAi ai)
{
    private static readonly SemaphoreSlim Exclusao = new(1);

    public async Task<string> Executar(Concurso concurso, IFormFile? arquivo, string? url, CancellationToken ct)
    {
        await Exclusao.WaitAsync(ct);
        try
        {
            url = string.IsNullOrWhiteSpace(url) ? null : url.Trim();
            if (url is not null && !ConcursoDados.PublicLink(url))
                throw new InvalidDataException("Informe uma URL HTTP ou HTTPS válida.");
            // Uma URL digitada solicita nova verificação. Formulário vazio usa a cópia já importada.
            var edital = arquivo is null && url is null
                ? await db.Editais.Where(e => e.ConcursoId == concurso.Id && (e.Url == null || e.Url == concurso.UrlEdital))
                    .OrderByDescending(e => e.Id).FirstOrDefaultAsync(ct)
                    ?? await Importar(concurso, null, concurso.UrlEdital, ct)
                : await Importar(concurso, arquivo, url, ct);
            if (edital.DataAnalise is not null)
                return "Este PDF já foi analisado. O resultado está nos editais importados.";
            if (!ai.Disponivel)
                return "PDF e texto salvos. Configure a chave da OpenAI para gerar a análise.";

            var resumo = await ai.Analisar(concurso.Cargo, edital.TextoExtraido, ct);
            edital.Resumo = resumo.Resumo;
            edital.ConteudoProgramatico = resumo.ConteudoProgramatico;
            edital.DataAnalise = DateTime.UtcNow;
            concurso.ResumoEdital = resumo.Resumo;
            concurso.ConteudoProgramatico = resumo.ConteudoProgramatico;
            concurso.AtualizadoEm = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return "Análise salva. Consulte o resumo e o conteúdo programático.";
        }
        finally { Exclusao.Release(); }
    }

    private async Task<Edital> Importar(Concurso concurso, IFormFile? arquivo, string? url, CancellationToken ct)
    {
        if (arquivo is null && string.IsNullOrWhiteSpace(url))
            throw new InvalidDataException("Anexe um PDF ou informe sua URL oficial.");

        byte[] bytes;
        if (arquivo is not null)
        {
            await using var stream = arquivo.OpenReadStream();
            bytes = await DownloadPublico.Ler(stream, DownloadPublico.LimitePdf, ct);
        }
        else bytes = await download.Obter(url!, DownloadPublico.LimitePdf, ct);

        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var existente = await db.Editais.SingleOrDefaultAsync(e => e.ConcursoId == concurso.Id && e.Hash == hash, ct);
        if (existente is not null)
        {
            if (existente.Url is null && url is not null)
            {
                existente.Url = url;
                concurso.UrlEdital = url;
                concurso.AtualizadoEm = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
            }
            return existente;
        }

        var nome = arquivo is null ? Uri.UnescapeDataString(new Uri(url!).Segments.LastOrDefault() ?? "") : Path.GetFileName(arquivo.FileName);
        var edital = new Edital
        {
            ConcursoId = concurso.Id, Nome = string.IsNullOrWhiteSpace(nome) || nome == "/" ? "Edital (PDF)" : nome,
            Url = url, Hash = hash, TextoExtraido = ExtracaoPdf.Ler(bytes, ct)
        };
        if (url is not null) concurso.UrlEdital = url;
        concurso.AtualizadoEm = DateTime.UtcNow;
        db.Editais.Add(edital);
        await db.SaveChangesAsync(ct);
        return edital;
    }
}
