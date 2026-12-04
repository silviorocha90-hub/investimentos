using Investimentos.Application.Interfaces;

namespace Investimentos.Application.Opcoes.AtualizarOperacaoOpcao
{
    public record AtualizarOperacaoOpcaoCommand(
        Guid Id,
        DateTime DataOperacao,
        DateTime Vencimento,
        decimal Strike,
        int Contratos,
        decimal Quantidade,
        decimal PremioUnitario,
        decimal Taxas,
        string Situacao,
        DateTime? DataFinalizacao,
        decimal? PrecoRecompraUnitario,
        decimal? ValorExecucao,
        decimal? ResultadoInformado,
        Guid? InvestidorId = null,
        string? TickerOpcao = null,
        string? TipoOpcao = null);

    public class AtualizarOperacaoOpcaoHandler
    {
        private readonly IOperacaoOpcaoCrudRepository _repository;

        public AtualizarOperacaoOpcaoHandler(
            IOperacaoOpcaoCrudRepository repository)
        {
            _repository = repository;
        }

        public async Task HandleAsync(
            AtualizarOperacaoOpcaoCommand command,
            CancellationToken cancellationToken)
        {
            var opcao =
                await _repository.ObterPorIdAsync(
                    command.Id,
                    cancellationToken);

            if (opcao is null)
            {
                throw new KeyNotFoundException(
                    "Operação de opção não encontrada.");
            }

            var situacaoAtual =
                opcao.Situacao
                    .Trim()
                    .ToUpperInvariant();

            var novaSituacao =
                command.Situacao
                    .Trim()
                    .ToUpperInvariant();

            var manterSituacao = novaSituacao == situacaoAtual;
            var encerrarExecutada = situacaoAtual == "EXECUTADA" && novaSituacao == "ENCERRADA";
            var situacaoEditavel = situacaoAtual is "ABERTA" or "EXECUTADA" or "ENCERRADA" or "EXPIRADA";

            if (!situacaoEditavel || (!manterSituacao && !encerrarExecutada))
            {
                throw new InvalidOperationException(
                    "Mantenha a situação atual da opção. Uma opção executada também pode ser alterada para ENCERRADA.");
            }

            Investimentos.Domain.Entities.Investidor? investidor = null;
            if (command.InvestidorId.HasValue)
            {
                if (command.InvestidorId.Value == Guid.Empty)
                    throw new ArgumentException("Selecione um investidor válido.");

                investidor = await _repository.ObterInvestidorPorIdAsync(
                    command.InvestidorId.Value, cancellationToken)
                    ?? throw new ArgumentException("Investidor não encontrado.");
            }

            var tickerOpcao = (command.TickerOpcao ?? opcao.TickerOpcao).Trim().ToUpperInvariant();
            var tipoOpcao = command.TipoOpcao ?? opcao.TipoOpcao;
            Investimentos.Domain.Entities.Ativo? ativo = null;
            if (tickerOpcao != opcao.TickerOpcao)
            {
                var raiz = ObterRaiz(tickerOpcao);
                if (string.IsNullOrEmpty(raiz))
                    throw new ArgumentException("Não foi possível identificar o ativo-base do ticker informado.");

                if (raiz != ObterRaiz(opcao.TickerOpcao))
                {
                    var mapeado = raiz switch
                    {
                        "PETR" => "PETR4", "CPLE" => "CPLE3", "SAPR" => "SAPR11",
                        "AXIA" => "AXIA3", "SANB" => "SANB4", "ALOS" => "ALOS3", _ => null,
                    };
                    var ativos = await _repository.ListarAtivosAsync(cancellationToken);
                    var candidatos = ativos.Where(a => mapeado is not null
                        ? a.Ticker.Codigo == mapeado
                        : a.Ticker.Codigo.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (candidatos.Count != 1)
                        throw new ArgumentException("O novo ticker deve identificar exatamente um ativo-base cadastrado. Confira o cadastro de ativos.");
                    ativo = candidatos[0];
                }
            }

            // Preserva os demais dados históricos da operação.
            // Preserva inclusive as taxas históricas: o endpoint não as recebe.
            opcao.AtualizarDados(
                opcao.DataOperacao,
                opcao.Vencimento,
                opcao.Strike,
                opcao.Contratos,
                command.Quantidade,
                command.PremioUnitario,
                opcao.Taxas);

            if (novaSituacao == "ENCERRADA")
            {
                opcao.AtualizarFinalizacao(
                    "ENCERRADA",
                    command.DataFinalizacao,
                    command.PrecoRecompraUnitario,
                    null);
            }

            opcao.AtualizarIdentificacao(tickerOpcao, tipoOpcao, ativo);
            if (investidor is not null) opcao.AlterarInvestidor(investidor);
            opcao.AtualizarResultadoInformado(command.ResultadoInformado);

            await _repository.SalvarAlteracoesAsync(
                cancellationToken);
        }
        private static string ObterRaiz(string ticker)
        {
            var letras = new string(ticker.Trim().ToUpperInvariant().TakeWhile(char.IsLetter).ToArray());
            return letras.Length > 1 ? letras[..^1] : string.Empty;
        }
    }
}