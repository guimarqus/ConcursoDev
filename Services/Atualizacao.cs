using ConcursoDev.Data;
using ConcursoDev.DTOs;
using ConcursoDev.Models;
using Microsoft.EntityFrameworkCore;

namespace ConcursoDev.Services;

public sealed class Atualizacao(IServiceScopeFactory scopes, ILogger<Atualizacao> logger)
{
    private readonly SemaphoreSlim exclusao = new(1);

    public async Task<HistoricoAtualizacao> Executar(DateOnly? dia, CancellationToken ct)
    {
        await exclusao.WaitAsync(ct);
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ConcursosDb>();
            if (dia is not null && await db.Historico.FirstOrDefaultAsync(h => h.DiaAgendado == dia, ct) is { } rodada)
                return rodada;

            var historico = new HistoricoAtualizacao { DiaAgendado = dia, DataExecucao = DateTime.UtcNow };
            var resultados = new List<ResultadoFonte>();
            var avisos = new List<string>();
            var fontesConsultadas = 0;
            try
            {
                await scope.ServiceProvider.GetRequiredService<FonteIfro>().Consultar(resultados, avisos, ct);
                fontesConsultadas++;
            }
            catch (Exception ex) when (FalhaDeFonte(ex, ct)) { avisos.Add($"IFRO: {ex.Message}"); }

            var ai = scope.ServiceProvider.GetRequiredService<OpenAi>();
            if (ai.PesquisaDisponivel)
            {
                try
                {
                    resultados.AddRange(await ai.Pesquisar(ct));
                    fontesConsultadas++;
                }
                catch (Exception ex) when (FalhaDeFonte(ex, ct)) { avisos.Add($"OpenAI: {ex.Message}"); }
            }

            try
            {
                var registros = await db.Concursos.ToListAsync(ct);
                var encontrados = new HashSet<Concurso>();
                var adicionados = new HashSet<Concurso>();
                var atualizados = new HashSet<Concurso>();
                var agora = DateTime.UtcNow;
                foreach (var resultado in resultados)
                {
                    var dados = resultado.Dados;
                    var identidade = dados.Key();
                    var concurso = registros.FirstOrDefault(c => c.Identidade == identidade ||
                        resultado.Chave is not null && c.FonteChave == resultado.Chave ||
                        ConcursoDados.Normalize(c.Cargo) == ConcursoDados.Normalize(dados.Cargo) &&
                        (MesmoLink(c.UrlOficial, dados.UrlOficial) || MesmoLink(c.UrlEdital, dados.UrlEdital)));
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
                        var fonteDireta = resultado.Chave is not null;
                        foreach (var prop in typeof(ConcursoDados).GetProperties())
                        {
                            if (prop.Name is nameof(Concurso.Orgao) or nameof(Concurso.Nome) or nameof(Concurso.Cargo))
                                continue;
                            var campo = atual.Property(prop.Name);
                            var valor = recebido[prop.Name];
                            if (valor is null || valor is string texto && string.IsNullOrWhiteSpace(texto) ||
                                Equals(campo.CurrentValue, valor)) continue;

                            // O portal oficial tem precedência em situação e links. Dados ausentes nunca apagam valores.
                            if (!fonteDireta && concurso.FonteChave is not null &&
                                (prop.Name == nameof(Concurso.Situacao) || prop.Name.StartsWith("Url")) &&
                                campo.CurrentValue is not null) continue;
                            if (fonteDireta && campo.CurrentValue is not null &&
                                prop.Name != nameof(Concurso.Situacao) && !prop.Name.StartsWith("Url")) continue;

                            campo.CurrentValue = valor;
                            concurso.AtualizadoEm = agora;
                            if (!adicionados.Contains(concurso)) atualizados.Add(concurso);
                        }
                        concurso.FonteChave ??= resultado.Chave;
                    }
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
                historico.Mensagem = (fontesConsultadas == 0 ? "Nenhuma fonte consultada com sucesso." :
                    ai.PesquisaDisponivel ? "Consulta ao IFRO e pesquisa web." : "Consulta ao IFRO. Pesquisa web pela OpenAI desativada ou sem chave.")
                    + (avisos.Count > 0 ? " " + string.Join(" ", avisos) : "");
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
            return historico;
        }
        finally { exclusao.Release(); }
    }

    private static bool MesmoLink(string? a, string? b) =>
        Uri.TryCreate(a, UriKind.Absolute, out var first) && Uri.TryCreate(b, UriKind.Absolute, out var second) &&
        Uri.Compare(first, second, UriComponents.Host | UriComponents.PathAndQuery,
            UriFormat.SafeUnescaped, StringComparison.OrdinalIgnoreCase) == 0;

    private static bool FalhaDeFonte(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or InvalidDataException || ex is OperationCanceledException && !ct.IsCancellationRequested;
}
