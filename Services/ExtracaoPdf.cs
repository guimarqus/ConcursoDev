using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace ConcursoDev.Services;

public static class ExtracaoPdf
{
    public static string Ler(byte[] bytes, CancellationToken ct)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw new InvalidDataException("O arquivo precisa ser um PDF válido.");
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            if (pdf.NumberOfPages > 300)
                throw new InvalidDataException("Use um PDF com até 300 páginas.");
            var texto = new StringBuilder();
            foreach (var page in pdf.GetPages())
            {
                ct.ThrowIfCancellationRequested();
                var content = ContentOrderTextExtractor.GetText(page);
                if (!string.IsNullOrWhiteSpace(content))
                    texto.AppendLine($"\n[Página {page.Number}]\n{content}");
                if (texto.Length > 600000)
                    throw new InvalidDataException("O texto excede 600 mil caracteres. Importe somente o edital e os anexos relevantes.");
            }
            if (texto.Length == 0)
                throw new InvalidDataException("O PDF não tem texto selecionável. Use uma versão com texto ou aplique OCR antes de importar.");
            return texto.ToString();
        }
        catch (Exception ex) when (ex is not (InvalidDataException or OperationCanceledException or OutOfMemoryException))
        {
            throw new InvalidDataException("Não foi possível extrair o texto deste PDF.", ex);
        }
    }
}
