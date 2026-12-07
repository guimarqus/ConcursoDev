namespace ConcursoDev.Models;

public enum Situacao
{
    Previsto, Autorizado, BancaDefinida, EditalPublicado, InscricoesAbertas,
    InscricoesEncerradas, Finalizado, Suspenso, Cancelado
}

public sealed class Concurso : DTOs.ConcursoDados
{
    public int Id { get; set; }
    public bool Favorito { get; set; }
    public DateTime CriadoEm { get; set; }
    public DateTime AtualizadoEm { get; set; }
    public DateTime? VerificadoEm { get; set; }
    public string? FonteChave { get; set; }
    public string? Fontes { get; set; }
    public string Identidade { get; set; } = "";
}

public sealed class Edital
{
    public int Id { get; set; }
    public int ConcursoId { get; set; }
    public string Nome { get; set; } = "";
    public string? Url { get; set; }
    public string Hash { get; set; } = "";
    public string TextoExtraido { get; set; } = "";
    public string? Resumo { get; set; }
    public string? ConteudoProgramatico { get; set; }
    public DateOnly? DataPublicacao { get; set; }
    public DateTime? DataAnalise { get; set; }
}

public sealed class HistoricoAtualizacao
{
    public int Id { get; set; }
    public DateTime DataExecucao { get; set; }
    public DateOnly? DiaAgendado { get; set; }
    public int ConcursosEncontrados { get; set; }
    public int ConcursosAdicionados { get; set; }
    public int ConcursosAtualizados { get; set; }
    public string Situacao { get; set; } = "";
    public string Mensagem { get; set; } = "";
}
