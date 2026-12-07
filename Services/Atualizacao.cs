using ConcursoDev.Data;
using ConcursoDev.DTOs;
using ConcursoDev.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace ConcursoDev.Services;

public sealed partial class Atualizacao(IServiceScopeFactory scopes, ILogger<Atualizacao> logger)
{
    private readonly SemaphoreSlim exclusao = new(1);
    private DateTime ultimaConclusao;

    public async Task<HistoricoAtualizacao> Executar(DateOnly? dia, CancellationToken ct)
    {
        var solicitadaEm = DateTime.UtcNow;
        await exclusao.WaitAsync(ct);
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ConcursosDb>();
            if (dia is not null && await db.Historico.FirstOrDefaultAsync(h => h.DiaAgendado == dia, ct) is { } rodada)
                return rodada;
            // Uma solicitação recebida durante outra consulta pode aproveitar o resultado dela.
            if (dia is null && ultimaConclusao >= solicitadaEm &&
                await db.Historico.OrderByDescending(h => h.Id).FirstOrDefaultAsync(ct) is { } recente) return recente;

            var historico = new HistoricoAtualizacao { DiaAgendado = dia, DataExecucao = DateTime.UtcNow };
            var resultados = new List<ResultadoFonte>();
            var avisos = new List<string>();
            var consultas = new List<string>();
            var fontesConsultadas = 0;
            try
            {
                await scope.ServiceProvider.GetRequiredService<FonteIfro>().Consultar(resultados, avisos, ct);
                fontesConsultadas++;
                consultas.Add("Portal do IFRO consultado.");
            }
            catch (Exception ex) when (FalhaDeFonte(ex, ct)) { avisos.Add($"IFRO: {ex.Message}"); }

            var ai = scope.ServiceProvider.GetRequiredService<OpenAi>();
            if (ai.PesquisaDisponivel)
            {
                try
                {
                    var monitorados = await db.Concursos.AsNoTracking()
                        .Where(c => c.Situacao != Situacao.Finalizado && c.Situacao != Situacao.Cancelado)
                        .OrderByDescending(c => c.Favorito).ThenBy(c => c.VerificadoEm).Take(12).ToListAsync(ct);
                    var pesquisa = await ai.Pesquisar(monitorados, ct);
                    resultados.AddRange(pesquisa.Resultados);
                    if (pesquisa.Rejeitados == 0 || pesquisa.Resultados.Count > 0) fontesConsultadas++;
                    consultas.Add($"OpenAI (web_search): {pesquisa.Resultados.Count} resultado(s) com fonte oficial.");
                    if (pesquisa.Rejeitados > 0)
                        avisos.Add($"OpenAI: {pesquisa.Rejeitados} resultado(s) descartado(s) por dados ou fontes insuficientes.");
                    if (pesquisa.LinksDescartados > 0)
                        avisos.Add($"OpenAI: {pesquisa.LinksDescartados} link(s) opcional(is) sem confirmação.");
                }
                catch (Exception ex) when (FalhaDeFonte(ex, ct)) { avisos.Add($"OpenAI: {ex.Message}"); }
            }
            else consultas.Add(ai.PesquisaHabilitada
                ? "Pesquisa web da OpenAI sem chave configurada."
                : "Pesquisa web da OpenAI desativada.");

            try
            {
                var registros = await db.Concursos.ToListAsync(ct);
                var encontrados = new HashSet<Concurso>();
                var adicionados = new HashSet<Concurso>();
                var atualizados = new HashSet<Concurso>();
                var atosDoPortal = new HashSet<Concurso>();
                var agora = DateTime.UtcNow;
                foreach (var resultado in resultados)
                {
                    var dados = resultado.Dados;
                    var identidade = dados.Key();
                    var fonteDireta = resultado.Chave is not null;
                    var concurso = registros.FirstOrDefault(c => c.Identidade == identidade ||
                        resultado.Chave is not null && c.FonteChave == resultado.Chave)
                        ?? registros.FirstOrDefault(c => MesmoConcurso(c, dados));
                    if (concurso is null)
                    {
                        concurso = new Concurso { CriadoEm = agora, FonteChave = resultado.Chave };
                        db.Concursos.Add(concurso);
                        db.Preencher(concurso, dados);
                        registros.Add(concurso);
                        adicionados.Add(concurso);
                    }
                    else
                    {
                        var atual = db.Entry(concurso);
                        var recebido = atual.CurrentValues.Clone();
                        recebido.SetValues(dados);
                        foreach (var prop in typeof(ConcursoDados).GetProperties())
                        {
                            if (prop.Name is nameof(Concurso.Orgao) or nameof(Concurso.Nome) or nameof(Concurso.Cargo))
                                continue;
                            var campo = atual.Property(prop.Name);
                            var valor = recebido[prop.Name];
                            if (valor is null || valor is string texto && string.IsNullOrWhiteSpace(texto) ||
                                Equals(campo.CurrentValue, valor)) continue;

                            if (prop.Name == nameof(Concurso.Situacao))
                            {
                                if (!fonteDireta && atosDoPortal.Contains(concurso)) continue;
                                // A existência do edital no portal não regride uma situação posterior já registrada.
                                if (fonteDireta && dados.Situacao == Situacao.EditalPublicado &&
                                    concurso.Situacao is >= Situacao.InscricoesAbertas) continue;
                            }
                            if (!fonteDireta && concurso.FonteChave is not null && campo.CurrentValue is not null &&
                                prop.Name is nameof(Concurso.UrlOficial) or nameof(Concurso.UrlEdital) or nameof(Concurso.UrlProvas))
                                continue;
                            if (fonteDireta && campo.CurrentValue is not null &&
                                prop.Name != nameof(Concurso.Situacao) && !prop.Name.StartsWith("Url")) continue;

                            campo.CurrentValue = valor;
                            concurso.AtualizadoEm = agora;
                            if (!adicionados.Contains(concurso)) atualizados.Add(concurso);
                        }
                        concurso.FonteChave ??= resultado.Chave;
                    }
                    if (fonteDireta && dados.Situacao is Situacao.Finalizado or Situacao.Suspenso or Situacao.Cancelado)
                        atosDoPortal.Add(concurso);
                    concurso.VerificadoEm = agora;
                    concurso.Fontes = string.Join("\n", (concurso.Fontes ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries)
                        .Concat(resultado.Fontes).Distinct(StringComparer.Ordinal));
                    encontrados.Add(concurso);
                }

                historico.ConcursosEncontrados = encontrados.Count;
                historico.ConcursosAdicionados = adicionados.Count;
                historico.ConcursosAtualizados = atualizados.Count;
                historico.Situacao = fontesConsultadas == 0 || avisos.Count > 0 && encontrados.Count == 0
                    ? "Falha" : avisos.Count == 0 ? "Concluída" : "Parcial";
                if (fontesConsultadas == 0) consultas.Insert(0, "Nenhuma fonte consultada com sucesso.");
                historico.Mensagem = string.Join(" ", consultas.Concat(avisos));
                db.Historico.Add(historico);
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                logger.LogError(ex, "Falha ao persistir atualização.");
                db.ChangeTracker.Clear();
                historico = new HistoricoAtualizacao
                {
                    DiaAgendado = dia, DataExecucao = DateTime.UtcNow, Situacao = "Falha",
                    Mensagem = "Falha ao salvar no SQLite. Execute a atualização novamente."
                };
                db.Historico.Add(historico);
                await db.SaveChangesAsync(ct);
            }
            ultimaConclusao = DateTime.UtcNow;
            return historico;
        }
        finally { exclusao.Release(); }
    }

    internal static bool MesmoConcurso(ConcursoDados a, ConcursoDados b)
    {
        if (Orgao(a.Orgao) != Orgao(b.Orgao) || Cargo(a.Cargo) != Cargo(b.Cargo)) return false;
        var editalA = NumeroEdital().Match(ConcursoDados.Normalize(a.Nome));
        var editalB = NumeroEdital().Match(ConcursoDados.Normalize(b.Nome));
        if (editalA.Success && editalB.Success)
            return editalA.Groups[1].Value == editalB.Groups[1].Value && editalA.Groups[2].Value == editalB.Groups[2].Value;
        return MesmoLink(a.UrlEdital, b.UrlEdital) || MesmoLink(a.UrlOficial, b.UrlOficial);
    }

    private static string Orgao(string value)
    {
        var texto = ConcursoDados.Normalize(value);
        return texto switch
        {
            "instituto federal de rondonia" or "instituto federal de educacao ciencia e tecnologia de rondonia" => "ifro",
            "tribunal regional eleitoral de rondonia" => "tre ro",
            "tribunal regional do trabalho da 14 regiao" or "tribunal regional do trabalho da 14a regiao" or "trt 14a regiao" => "trt 14",
            "tribunal de justica de rondonia" or "tjro" => "tj ro",
            "ministerio publico de rondonia" or "mpro" => "mp ro",
            _ => texto
        };
    }

    private static string Cargo(string value)
    {
        var texto = ConcursoDados.Normalize(value);
        texto = Regex.Replace(texto, @"\b(area|especialidade|apoio especializado)\b", " ");
        texto = Regex.Replace(texto, @"\b(ti|tecnologia (da|de) informacao)\b", "tecnologia informacao");
        return Regex.Replace(texto, @"\s+", " ").Trim();
    }

    [GeneratedRegex(@"\bedital\s+(?:(?:de abertura|no?|n o)\s+)*(?:0*)(\d+)\s+(\d{4})\b")]
    private static partial Regex NumeroEdital();

    private static bool MesmoLink(string? a, string? b) =>
        Uri.TryCreate(a, UriKind.Absolute, out var first) && Uri.TryCreate(b, UriKind.Absolute, out var second) &&
        (first.AbsolutePath.TrimEnd('/').Count(c => c == '/') >= 2 || first.Query.Length > 0) &&
        Uri.Compare(first, second, UriComponents.Host | UriComponents.PathAndQuery,
            UriFormat.UriEscaped, StringComparison.Ordinal) == 0;

    private static bool FalhaDeFonte(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or InvalidDataException || ex is OperationCanceledException && !ct.IsCancellationRequested;
}
