using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ConcursoDev.Models;

namespace ConcursoDev.DTOs;

public class ConcursoDados : IValidatableObject
{
    [Required, StringLength(300)] public string Orgao { get; set; } = "";
    [Required, StringLength(300)] public string Nome { get; set; } = "";
    [Required, StringLength(300)] public string Cargo { get; set; } = "";
    [Range(0, double.MaxValue)] public decimal? Remuneracao { get; set; }
    [Range(0, int.MaxValue)] public int? Vagas { get; set; }
    public bool? CadastroReserva { get; set; }
    public string? Escolaridade { get; set; }
    public string? FormacaoExigida { get; set; }
    public string? Jornada { get; set; }
    public string? Localizacao { get; set; }
    public string? Banca { get; set; }
    [Required, EnumDataType(typeof(Situacao))] public Situacao? Situacao { get; set; }
    public DateOnly? DataInicioInscricao { get; set; }
    public DateOnly? DataFimInscricao { get; set; }
    [Range(0, double.MaxValue)] public decimal? ValorInscricao { get; set; }
    public DateOnly? DataProva { get; set; }
    public string? UrlOficial { get; set; }
    public string? UrlEdital { get; set; }
    public string? UrlInscricao { get; set; }
    public string? UrlQConcursos { get; set; }
    public string? UrlEstrategia { get; set; }
    public string? UrlBanca { get; set; }
    public string? UrlProvas { get; set; }
    public string? ResumoEdital { get; set; }
    public string? ConteudoProgramatico { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var link in new[] { UrlOficial, UrlEdital, UrlInscricao, UrlQConcursos, UrlEstrategia, UrlBanca, UrlProvas })
            if (!string.IsNullOrWhiteSpace(link) && !PublicLink(link))
                yield return new ValidationResult("Informe links HTTP ou HTTPS válidos.");
        if (DataInicioInscricao > DataFimInscricao)
            yield return new ValidationResult("O fim das inscrições deve ser posterior ou igual ao início.");
    }

    public static bool PublicLink(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var uri) &&
        uri.Scheme is "https" or "http" && uri.UserInfo.Length == 0;

    public static string Normalize(string value) => Regex.Replace(
        string.Concat(value.Normalize(NormalizationForm.FormKD).Where(c =>
            CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
            .ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();

    public string Key() => string.Join("|", Normalize(Orgao), Normalize(Nome), Normalize(Cargo));
}

public record FavoritoDados(bool Favorito);
