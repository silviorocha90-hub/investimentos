using System.Net.Mail;

namespace Investimentos.Api.AssistenteIa;

public static class RemetenteRelatorioIa
{
    public static string Obter(IConfiguration configuration)
    {
        var remetente = configuration["EMAIL_FROM"];
        if (string.IsNullOrWhiteSpace(remetente))
            throw new ConfiguracaoEmailRelatorioException("EMAIL_FROM não configurado. Use um endereço do domínio verificado no Resend.");
        if (!MailAddress.TryCreate(remetente, out var endereco))
            throw new ConfiguracaoEmailRelatorioException("EMAIL_FROM inválido. Informe um endereço do domínio verificado no Resend.");
        if (endereco.Host.Equals("resend.dev", StringComparison.OrdinalIgnoreCase) ||
            endereco.Host.EndsWith(".resend.dev", StringComparison.OrdinalIgnoreCase))
            throw new ConfiguracaoEmailRelatorioException("EMAIL_FROM usa o remetente de testes do Resend, que não permite enviar aos investidores. Configure Aportiva <relatorios@email.aportiva.com.br> e reinicie a API.");
        return remetente.Trim();
    }
}

public sealed record ResultadoReenvioRelatorioIa(
    int Enviados, int Falhas, int SemRelatorio, IReadOnlyList<string> Erros);

public sealed class FalhaEnvioRelatorioIaException : Exception
{
    public Guid RelatorioId { get; }
    public FalhaEnvioRelatorioIaException(Guid relatorioId, IReadOnlyList<string> falhas)
        : base($"Análise gerada e salva, mas houve {falhas.Count} falha(s) no envio de notificações. " +
            string.Join(" | ", falhas) + " Corrija a causa e use Reenviar e-mails; não é necessário gerar outra análise.")
    {
        RelatorioId = relatorioId;
    }
}

public sealed class ConfiguracaoEmailRelatorioException(string mensagem) : InvalidOperationException(mensagem) { }
