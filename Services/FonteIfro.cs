using System.Text;
using System.Text.RegularExpressions;
using ConcursoDev.DTOs;
using ConcursoDev.Models;
using HtmlAgilityPack;

namespace ConcursoDev.Services;

public record ResultadoFonte(ConcursoDados Dados, string? Chave, string[] Fontes);

public sealed partial class FonteIfro(DownloadPublico download)
{
    private static readonly Uri Portal = new("https://selecao.ifro.edu.br/tecnico-administrativo");
    private const string Edital2024 = "https://selecao.ifro.edu.br/component/phocadownload/category/1638-concurso-publico-tae-2024?download=19075%3Aedital-n-21-2024-extrato-da-publicacao-no-dou";

    public async Task Consultar(List<ResultadoFonte> results, List<string> avisos, CancellationToken ct)
    {
        var indexLinks = await Links(Portal, ct);
        var pages = indexLinks.Where(x => Regex.IsMatch(x.Url.AbsolutePath, @"/tecnico-administrativo/\d+-"))
            .DistinctBy(x => x.Url.AbsolutePath).Take(8).ToList();
        if (pages.Count == 0) throw new InvalidDataException("A lista de concursos não estava acessível.");

        foreach (var page in pages)
        {
            try
            {
                var links = await Links(page.Url, ct);
                var numero = NumeroEdital().Match(ConcursoDados.Normalize(page.Texto));
                var pdf = links.FirstOrDefault(l => numero.Success &&
                    ConcursoDados.Normalize(l.Texto).Contains(numero.Value, StringComparison.Ordinal) &&
                    !Regex.IsMatch(ConcursoDados.Normalize(l.Texto), "retific|cancel|suspens|convoca|resultado|gabarito|homolog"))?.Url;
                if (numero.Success && numero.Value.EndsWith("21 2024")) pdf = new Uri(Edital2024);
                if (pdf is null && numero.Success)
                {
                    avisos.Add($"IFRO: edital original indisponível para {page.Texto}.");
                    continue;
                }
                if (pdf is null) continue;

                var texto = ExtracaoPdf.Ler(await download.Obter(pdf.AbsoluteUri, DownloadPublico.LimitePdf, ct, Portal.Host), ct);
                var situacao = Classificar(links.Select(l => ConcursoDados.Normalize(l.Texto)));
                var prova = links.FirstOrDefault(l => Regex.IsMatch(ConcursoDados.Normalize(l.Texto), @"^caderno[s]? de prova\b"))?.Url;
                foreach (var cargo in Cargos(texto))
                {
                    var dados = new ConcursoDados
                    {
                        Orgao = "IFRO", Nome = page.Texto, Cargo = cargo, Localizacao = "Rondônia",
                        Situacao = situacao, UrlOficial = page.Url.AbsoluteUri, UrlEdital = pdf.AbsoluteUri,
                        UrlProvas = prova?.AbsoluteUri
                    };
                    results.Add(new(dados, $"IFRO:{page.Url.AbsolutePath.Split('/').Last().Split('-')[0]}:{ConcursoDados.Normalize(cargo)}",
                        [Portal.AbsoluteUri, page.Url.AbsoluteUri, pdf.AbsoluteUri]));
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidDataException || ex is OperationCanceledException && !ct.IsCancellationRequested)
            {
                avisos.Add($"IFRO: não foi possível verificar {page.Texto}. {ex.Message}");
            }
        }
    }

    private static Situacao Classificar(IEnumerable<string> links)
    {
        var situacoes = links.ToArray();
        if (situacoes.Any(x => Regex.IsMatch(x, @"cancelamento do concurso|concurso publico cancelado"))) return Situacao.Cancelado;
        if (situacoes.Any(x => Regex.IsMatch(x, @"suspensao do concurso|concurso publico suspenso")) &&
            !situacoes.Any(x => Regex.IsMatch(x, @"retomada do concurso|homologacao do resultado final"))) return Situacao.Suspenso;
        if (situacoes.Any(x => x.Contains("homologacao do resultado final"))) return Situacao.Finalizado;
        if (situacoes.Any(x => Regex.IsMatch(x, "resultado (final|provisorio) da prova|gabarito (definitivo|provisorio)"))) return Situacao.InscricoesEncerradas;
        return Situacao.EditalPublicado;
    }

    private static IEnumerable<string> Cargos(string texto)
    {
        var normal = ConcursoDados.Normalize(texto);
        if (Regex.IsMatch(normal, @"\banalista (de|em) tecnologia da informacao\b"))
            yield return "Analista de Tecnologia da Informação";
        if (Regex.IsMatch(normal, @"\btecnico (de|em) tecnologia da informacao\b"))
            yield return "Técnico de Tecnologia da Informação";
        if (Regex.IsMatch(normal, @"\btecnico (em |de )?laboratorio (area )?informatica\b"))
            yield return "Técnico em Laboratório – Informática";
    }

    private async Task<List<Link>> Links(Uri url, CancellationToken ct)
    {
        var bytes = await download.Obter(url.AbsoluteUri, 2 * 1024 * 1024, ct, Portal.Host);
        var doc = new HtmlDocument();
        doc.LoadHtml(Encoding.UTF8.GetString(bytes));
        return doc.DocumentNode.Descendants("a").Select(a =>
            (Text: Regex.Replace(HtmlEntity.DeEntitize(a.InnerText), @"\s+", " ").Trim(),
            Url: Uri.TryCreate(url, HtmlEntity.DeEntitize(a.GetAttributeValue("href", "")), out var target) ? target : null))
            .Where(a => a.Text.Length > 0 && a.Url?.Host == Portal.Host && a.Url.Scheme == "https")
            .Select(a => new Link(a.Text, a.Url!)).ToList();
    }

    private record Link(string Texto, Uri Url);

    [GeneratedRegex(@"\bedital n(?:\s?o)?\s+\d+ \d{4}\b")]
    private static partial Regex NumeroEdital();
}
