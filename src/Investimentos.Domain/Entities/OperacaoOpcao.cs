namespace Investimentos.Domain.Entities
{
    public class OperacaoOpcao
    {
        public Guid Id { get; private set; }

        public Guid InvestidorId { get; private set; }
        public Investidor Investidor { get; private set; }

        public Guid AtivoId { get; private set; }
        public Ativo Ativo { get; private set; }

        public string TickerOpcao { get; private set; }
        public string TipoOpcao { get; private set; }
        public string Natureza { get; private set; }

        public DateTime DataOperacao { get; private set; }
        public DateTime Vencimento { get; private set; }
        public DateTime? DataFinalizacao { get; private set; }

        public decimal Strike { get; private set; }
        public int Contratos { get; private set; }
        public decimal Quantidade { get; private set; }

        public decimal PremioUnitario { get; private set; }
        public decimal Taxas { get; private set; }

        // Cotacao indicativa de mercado; nao representa recompra efetiva.
        public decimal? PrecoMercadoAtual { get; private set; }
        public DateTime? DataAtualizacaoCotacao { get; private set; }

        public decimal? PrecoRecompraUnitario { get; private set; }
        public decimal? ValorExecucao { get; private set; }
        public decimal? ResultadoInformado { get; private set; }

        public string Situacao { get; private set; }

        public void AtualizarCotacaoMercado(decimal preco, DateTime dataAtualizacao)
        {
            if (preco < 0) throw new ArgumentOutOfRangeException(nameof(preco));
            PrecoMercadoAtual = preco;
            DataAtualizacaoCotacao = dataAtualizacao;
        }

        public decimal PremioTotal =>
            Quantidade * PremioUnitario;

        public decimal? ValorRecompraTotal =>
            PrecoRecompraUnitario.HasValue
                ? Quantidade * PrecoRecompraUnitario.Value
                : null;

        public decimal? ResultadoFinal
        {
            get
            {
                if (Situacao == "ABERTA")
                {
                    return null;
                }

                if (ResultadoInformado.HasValue)
                {
                    return ResultadoInformado.Value;
                }

                if (Situacao == "ENCERRADA")
                {
                    if (!ValorRecompraTotal.HasValue)
                    {
                        return null;
                    }

                    return Natureza == "VENDA"
                        ? PremioTotal - ValorRecompraTotal.Value - Taxas
                        : ValorRecompraTotal.Value - PremioTotal - Taxas;
                }

                if (Situacao == "EXECUTADA")
                {
                    return Natureza == "VENDA"
                        ? PremioTotal - Taxas
                        : -PremioTotal - Taxas;
                }

                if (Situacao == "EXPIRADA")
                {
                    return Natureza == "VENDA"
                        ? PremioTotal - Taxas
                        : -PremioTotal - Taxas;
                }

                return null;
            }
        }

        private OperacaoOpcao()
        {
            Investidor = null!;
            Ativo = null!;
            TickerOpcao = string.Empty;
            TipoOpcao = string.Empty;
            Natureza = string.Empty;
            Situacao = string.Empty;
        }

        public OperacaoOpcao(
            Investidor investidor,
            Ativo ativo,
            string tickerOpcao,
            string tipoOpcao,
            string natureza,
            DateTime dataOperacao,
            DateTime vencimento,
            decimal strike,
            int contratos,
            decimal quantidade,
            decimal premioUnitario,
            decimal taxas = 0,
            decimal? resultadoInformado = null)
        {
            ValidarDados(
                investidor,
                ativo,
                tickerOpcao,
                tipoOpcao,
                natureza,
                dataOperacao,
                vencimento,
                strike,
                contratos,
                quantidade,
                premioUnitario,
                taxas);

            Id = Guid.NewGuid();

            Investidor = investidor;
            InvestidorId = investidor.Id;

            Ativo = ativo;
            AtivoId = ativo.Id;

            TickerOpcao =
                tickerOpcao.Trim().ToUpperInvariant();

            TipoOpcao =
                tipoOpcao.Trim().ToUpperInvariant();

            Natureza =
                natureza.Trim().ToUpperInvariant();

            DataOperacao = dataOperacao;
            Vencimento = vencimento;

            Strike = strike;
            Contratos = contratos;
            Quantidade = quantidade;

            PremioUnitario = premioUnitario;
            Taxas = taxas;
            ResultadoInformado = resultadoInformado;

            Situacao = "ABERTA";
        }

        public void AtualizarDados(
            DateTime dataOperacao,
            DateTime vencimento,
            decimal strike,
            int contratos,
            decimal quantidade,
            decimal premioUnitario,
            decimal taxas)
        {
            if (vencimento.Date < dataOperacao.Date)
            {
                throw new ArgumentException(
                    "O vencimento não pode ser anterior à operação.");
            }

            if (strike <= 0)
            {
                throw new ArgumentException(
                    "O strike deve ser maior que zero.");
            }

            if (contratos <= 0)
            {
                throw new ArgumentException(
                    "A quantidade de contratos deve ser maior que zero.");
            }

            if (quantidade <= 0)
            {
                throw new ArgumentException(
                    "A quantidade deve ser maior que zero.");
            }

            if (premioUnitario < 0)
            {
                throw new ArgumentException(
                    "O prêmio não pode ser negativo.");
            }

            if (taxas < 0)
            {
                throw new ArgumentException(
                    "As taxas não podem ser negativas.");
            }

            DataOperacao = dataOperacao;
            Vencimento = vencimento;
            Strike = strike;
            Contratos = contratos;
            Quantidade = quantidade;
            PremioUnitario = premioUnitario;
            Taxas = taxas;
        }

        public void AtualizarIdentificacao(string tickerOpcao, string tipoOpcao, Ativo? ativo = null)
        {
            if (string.IsNullOrWhiteSpace(tickerOpcao) || tickerOpcao.Trim().Length > 30 ||
                !tickerOpcao.Trim().All(c => char.IsAsciiLetterOrDigit(c)))
                throw new ArgumentException("Informe um ticker de opção válido, com até 30 letras e números.");

            var ticker = tickerOpcao.Trim().ToUpperInvariant();
            var tipo = tipoOpcao?.Trim().ToUpperInvariant();
            if (tipo is not ("PUT" or "CALL"))
                throw new ArgumentException("O tipo da opção deve ser PUT ou CALL.");

            if (TickerOpcao != ticker)
            {
                PrecoMercadoAtual = null;
                DataAtualizacaoCotacao = null;
            }
            TickerOpcao = ticker;
            TipoOpcao = tipo;
            if (ativo is not null)
            {
                Ativo = ativo;
                AtivoId = ativo.Id;
            }
        }

        public void AlterarInvestidor(Investidor investidor)
        {
            ArgumentNullException.ThrowIfNull(investidor);
            Investidor = investidor;
            InvestidorId = investidor.Id;
        }

        public void AtualizarResultadoInformado(
            decimal? resultadoInformado)
        {
            ResultadoInformado =
                resultadoInformado;
        }

        public void AtualizarFinalizacao(
            string situacao,
            DateTime? dataFinalizacao,
            decimal? precoRecompraUnitario,
            decimal? valorExecucao)
        {
            var situacaoNormalizada =
                situacao.Trim().ToUpperInvariant();

            if (situacaoNormalizada != "ENCERRADA" &&
                situacaoNormalizada != "EXECUTADA")
            {
                throw new ArgumentException(
                    "A situação deve ser ENCERRADA ou EXECUTADA.");
            }

            if (dataFinalizacao.HasValue)
            {
                ValidarDataFinalizacao(
                    dataFinalizacao.Value);
            }

            if (precoRecompraUnitario.HasValue &&
                precoRecompraUnitario.Value < 0)
            {
                throw new ArgumentException(
                    "O preço unitário de recompra não pode ser negativo.");
            }

            if (valorExecucao.HasValue &&
                valorExecucao.Value < 0)
            {
                throw new ArgumentException(
                    "O valor de execução não pode ser negativo.");
            }

            if (situacaoNormalizada == "ENCERRADA")
            {
                if (!dataFinalizacao.HasValue)
                {
                    throw new ArgumentException(
                        "A data de finalização é obrigatória para encerrar a opção.");
                }

                if (!precoRecompraUnitario.HasValue)
                {
                    throw new ArgumentException(
                        "O preço de recompra é obrigatório para encerrar a opção.");
                }

                DataFinalizacao =
                    dataFinalizacao.Value;
                PrecoRecompraUnitario =
                    precoRecompraUnitario.Value;
                ValorExecucao = null;
            }
            else
            {
                DataFinalizacao =
                    dataFinalizacao;
                PrecoRecompraUnitario = null;
                ValorExecucao =
                    valorExecucao;
            }

            Situacao =
                situacaoNormalizada;
        }


        public void Encerrar(
            DateTime dataFinalizacao,
            decimal precoRecompraUnitario)
        {
            if (Situacao != "ABERTA")
            {
                throw new InvalidOperationException(
                    "Somente uma opção aberta pode ser encerrada.");
            }

            ValidarDataFinalizacao(
                dataFinalizacao);

            if (precoRecompraUnitario < 0)
            {
                throw new ArgumentException(
                    "O preço unitário de recompra não pode ser negativo.");
            }

            DataFinalizacao = dataFinalizacao;
            PrecoRecompraUnitario = precoRecompraUnitario;
            ValorExecucao = null;

            Situacao = "ENCERRADA";
        }

        public void MarcarExercida(
            decimal? valorExecucao = null)
        {
            if (Situacao != "ABERTA")
            {
                throw new InvalidOperationException(
                    "Somente uma opção aberta pode ser executada.");
            }

            if (valorExecucao.HasValue &&
                valorExecucao.Value < 0)
            {
                throw new ArgumentException(
                    "O valor de execução não pode ser negativo.");
            }

            DataFinalizacao = null;
            PrecoRecompraUnitario = null;
            ValorExecucao = valorExecucao;

            Situacao = "EXECUTADA";
        }

        public void MarcarExpirada(
            DateTime? dataFinalizacao = null)
        {
            if (Situacao != "ABERTA")
            {
                throw new InvalidOperationException(
                    "Somente uma opção aberta pode ser marcada como expirada.");
            }

            var data =
                dataFinalizacao ?? Vencimento;

            ValidarDataFinalizacao(data);

            DataFinalizacao = data;
            PrecoRecompraUnitario = null;
            ValorExecucao = null;

            Situacao = "EXPIRADA";
        }

        private static void ValidarDados(
            Investidor investidor,
            Ativo ativo,
            string tickerOpcao,
            string tipoOpcao,
            string natureza,
            DateTime dataOperacao,
            DateTime vencimento,
            decimal strike,
            int contratos,
            decimal quantidade,
            decimal premioUnitario,
            decimal taxas)
        {
            if (investidor is null)
            {
                throw new ArgumentException(
                    "O investidor é obrigatório.");
            }

            if (ativo is null)
            {
                throw new ArgumentException(
                    "O ativo objeto é obrigatório.");
            }

            if (string.IsNullOrWhiteSpace(tickerOpcao))
            {
                throw new ArgumentException(
                    "O ticker da opção é obrigatório.");
            }

            var tipo =
                tipoOpcao?.Trim().ToUpperInvariant();

            if (tipo != "PUT" &&
                tipo != "CALL")
            {
                throw new ArgumentException(
                    "O tipo da opção deve ser PUT ou CALL.");
            }

            var naturezaNormalizada =
                natureza?.Trim().ToUpperInvariant();

            if (naturezaNormalizada != "COMPRA" &&
                naturezaNormalizada != "VENDA")
            {
                throw new ArgumentException(
                    "A natureza deve ser COMPRA ou VENDA.");
            }

            if (vencimento.Date < dataOperacao.Date)
            {
                throw new ArgumentException(
                    "O vencimento não pode ser anterior à operação.");
            }

            if (strike <= 0)
            {
                throw new ArgumentException(
                    "O strike deve ser maior que zero.");
            }

            if (contratos <= 0)
            {
                throw new ArgumentException(
                    "A quantidade de contratos deve ser maior que zero.");
            }

            if (quantidade <= 0)
            {
                throw new ArgumentException(
                    "A quantidade deve ser maior que zero.");
            }

            if (premioUnitario < 0)
            {
                throw new ArgumentException(
                    "O prêmio não pode ser negativo.");
            }

            if (taxas < 0)
            {
                throw new ArgumentException(
                    "As taxas não podem ser negativas.");
            }
        }

        private void ValidarDataFinalizacao(
            DateTime dataFinalizacao)
        {
            if (dataFinalizacao.Date < DataOperacao.Date)
            {
                throw new ArgumentException(
                    "A data de finalização não pode ser anterior à operação.");
            }
        }
    }
}