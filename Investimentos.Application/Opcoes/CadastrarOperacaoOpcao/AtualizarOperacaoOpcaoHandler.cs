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
        Guid? InvestidorId = null);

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

            // Quantidade, prêmio e investidor são editáveis nos dados da operação.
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

            if (investidor is not null) opcao.AlterarInvestidor(investidor);
            opcao.AtualizarResultadoInformado(command.ResultadoInformado);

            await _repository.SalvarAlteracoesAsync(
                cancellationToken);
        }
    }
}