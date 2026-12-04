using Investimentos.Application.Interfaces;
using Investimentos.Application.Opcoes.AtualizarOperacaoOpcao;
using Investimentos.Application.Opcoes.ExcluirOperacaoOpcao;
using Investimentos.Domain.Entities;
using Investimentos.Domain.ValueObjects;

namespace Investimentos.Application.Tests.Opcoes;

public class AtualizarExcluirOperacaoOpcaoHandlerTests
{
    [Fact]
    public async Task Atualizar_ExecutadaParaEncerrada_DevePersistirResultado()
    {
        var opcao = CriarOpcaoExecutada();
        var repository = new FakeRepository(opcao);
        var handler = new AtualizarOperacaoOpcaoHandler(repository);
        var finalizacao = new DateTime(2026, 9, 15);

        await handler.HandleAsync(
            CriarCommand(
                opcao,
                situacao: "ENCERRADA",
                dataFinalizacao: finalizacao,
                precoRecompra: 0.40m,
                resultadoInformado: 75m),
            CancellationToken.None);

        Assert.Equal("ENCERRADA", opcao.Situacao);
        Assert.Equal(finalizacao, opcao.DataFinalizacao);
        Assert.Equal(0.40m, opcao.PrecoRecompraUnitario);
        Assert.Equal(75m, opcao.ResultadoInformado);
        Assert.Equal(75m, opcao.ResultadoFinal);
        Assert.Equal(1, repository.Salvamentos);
    }

    [Fact]
    public async Task Atualizar_ExecutadaSemDataFinalizacao_DeveFalhar()
    {
        var opcao = CriarOpcaoExecutada();
        var handler = new AtualizarOperacaoOpcaoHandler(new FakeRepository(opcao));

        await Assert.ThrowsAsync<ArgumentException>(
            () => handler.HandleAsync(
                CriarCommand(
                    opcao,
                    situacao: "ENCERRADA",
                    dataFinalizacao: null,
                    precoRecompra: 0.40m),
                CancellationToken.None));
    }

    [Fact]
    public async Task Atualizar_ExecutadaSemPrecoRecompra_DeveFalhar()
    {
        var opcao = CriarOpcaoExecutada();
        var handler = new AtualizarOperacaoOpcaoHandler(new FakeRepository(opcao));

        await Assert.ThrowsAsync<ArgumentException>(
            () => handler.HandleAsync(
                CriarCommand(
                    opcao,
                    situacao: "ENCERRADA",
                    dataFinalizacao: new DateTime(2026, 9, 15),
                    precoRecompra: null),
                CancellationToken.None));
    }

    [Fact]
    public async Task Atualizar_Aberta_DeveFalhar()
    {
        var opcao = CriarOpcao();
        var handler = new AtualizarOperacaoOpcaoHandler(new FakeRepository(opcao));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.HandleAsync(
                CriarCommand(
                    opcao,
                    situacao: "EXECUTADA"),
                CancellationToken.None));
    }

    [Fact]
    public async Task Atualizar_OpcaoFinalizadaNaoPodeMudarSituacao()
    {
        var opcao = CriarOpcao();
        opcao.MarcarExpirada();
        var handler = new AtualizarOperacaoOpcaoHandler(new FakeRepository(opcao));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.HandleAsync(
                CriarCommand(opcao, situacao: "EXECUTADA"),
                CancellationToken.None));
    }

    [Fact]
    public async Task Atualizar_OpcaoInexistente_DeveFalhar()
    {
        var handler = new AtualizarOperacaoOpcaoHandler(new FakeRepository());

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => handler.HandleAsync(
                new AtualizarOperacaoOpcaoCommand(
                    Guid.NewGuid(),
                    DateTime.Today,
                    DateTime.Today.AddDays(30),
                    10m, 1, 100, 1m, 0,
                    "ABERTA", null, null, null, null),
                CancellationToken.None));
    }

    [Theory]
    [InlineData("ABERTA")]
    [InlineData("EXECUTADA")]
    [InlineData("ENCERRADA")]
    [InlineData("EXPIRADA")]
    public async Task Atualizar_QuantidadeEPremio_DevePreservarSituacaoETaxas(string situacao)
    {
        var opcao = CriarOpcao();
        if (situacao == "EXECUTADA") opcao.MarcarExercida(500m);
        if (situacao == "ENCERRADA") opcao.Encerrar(new DateTime(2026, 9, 15), 0.40m);
        if (situacao == "EXPIRADA") opcao.MarcarExpirada();
        var dataAnterior = opcao.DataFinalizacao;
        var execucaoAnterior = opcao.ValorExecucao;
        var repository = new FakeRepository(opcao);
        var handler = new AtualizarOperacaoOpcaoHandler(repository);
        var command = CriarCommand(opcao, situacao, dataAnterior, opcao.PrecoRecompraUnitario)
            with { Quantidade = 1000m, PremioUnitario = 2.12345678m, Taxas = 0m };

        await handler.HandleAsync(command, CancellationToken.None);

        Assert.Equal(1000m, opcao.Quantidade);
        Assert.Equal(2.12345678m, opcao.PremioUnitario);
        Assert.Equal(2123.45678m, opcao.PremioTotal);
        Assert.Equal(5m, opcao.Taxas);
        Assert.Equal(situacao, opcao.Situacao);
        Assert.Equal(dataAnterior, opcao.DataFinalizacao);
        Assert.Equal(execucaoAnterior, opcao.ValorExecucao);
        if (situacao == "ENCERRADA") Assert.Equal(1718.45678m, opcao.ResultadoFinal);
        Assert.Equal(1, repository.Salvamentos);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-10, 1)]
    [InlineData(100, -1)]
    public async Task Atualizar_ValoresInvalidos_NaoDeveSalvar(int quantidade, int premio)
    {
        var opcao = CriarOpcaoExecutada();
        var repository = new FakeRepository(opcao);
        var handler = new AtualizarOperacaoOpcaoHandler(repository);
        var command = CriarCommand(opcao, "EXECUTADA")
            with { Quantidade = quantidade, PremioUnitario = premio };

        await Assert.ThrowsAsync<ArgumentException>(() => handler.HandleAsync(command, CancellationToken.None));
        Assert.Equal(0, repository.Salvamentos);
        Assert.Equal(500m, opcao.Quantidade);
        Assert.Equal(1.41m, opcao.PremioUnitario);
    }

    [Fact]
    public async Task Atualizar_PremioZero_DevePreservarResultadoInformado()
    {
        var opcao = CriarOpcaoExecutada();
        opcao.AtualizarResultadoInformado(75m);
        var repository = new FakeRepository(opcao);
        var handler = new AtualizarOperacaoOpcaoHandler(repository);

        await handler.HandleAsync(CriarCommand(opcao, "EXECUTADA", resultadoInformado: 75m)
            with { Quantidade = 1000m, PremioUnitario = 0m }, CancellationToken.None);

        Assert.Equal(0m, opcao.PremioTotal);
        Assert.Equal(75m, opcao.ResultadoFinal);
        Assert.Equal(1, repository.Salvamentos);
    }

    [Fact]
    public async Task Atualizar_Investidor_DeveManterOperacaoEValores()
    {
        var opcao = CriarOpcaoExecutada();
        var id = opcao.Id;
        var destino = new Investidor("Simone");
        var repository = new FakeRepository(opcao) { InvestidorDestino = destino };
        var handler = new AtualizarOperacaoOpcaoHandler(repository);

        await handler.HandleAsync(CriarCommand(opcao, "EXECUTADA") with { InvestidorId = destino.Id }, CancellationToken.None);

        Assert.Equal(id, opcao.Id);
        Assert.Equal(destino.Id, opcao.InvestidorId);
        Assert.Same(destino, opcao.Investidor);
        Assert.Equal("EXECUTADA", opcao.Situacao);
        Assert.Equal(500m, opcao.Quantidade);
        Assert.Equal(1.41m, opcao.PremioUnitario);
        Assert.Equal(5m, opcao.Taxas);
        Assert.Equal(500m, opcao.ValorExecucao);
        Assert.Equal(1, repository.Salvamentos);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atualizar_InvestidorVazioOuInexistente_NaoDeveSalvar(bool vazio)
    {
        var opcao = CriarOpcaoExecutada();
        var origem = opcao.InvestidorId;
        var repository = new FakeRepository(opcao);
        var handler = new AtualizarOperacaoOpcaoHandler(repository);

        await Assert.ThrowsAsync<ArgumentException>(() => handler.HandleAsync(
            CriarCommand(opcao, "EXECUTADA") with { InvestidorId = vazio ? Guid.Empty : Guid.NewGuid() }, CancellationToken.None));

        Assert.Equal(origem, opcao.InvestidorId);
        Assert.Equal(0, repository.Salvamentos);
    }

    [Fact]
    public async Task Atualizar_TickerETipo_NormalizaEPreservaHistorico()
    {
        var opcao = CriarOpcaoExecutada();
        var ativoId = opcao.AtivoId;
        opcao.AtualizarCotacaoMercado(2.50m, new DateTime(2026, 12, 4));
        var repository = new FakeRepository(opcao);
        var handler = new AtualizarOperacaoOpcaoHandler(repository);
        await handler.HandleAsync(CriarCommand(opcao, "EXECUTADA")
            with { TickerOpcao = " valee780 ", TipoOpcao = "call" }, CancellationToken.None);

        Assert.Equal("VALEE780", opcao.TickerOpcao);
        Assert.Equal("CALL", opcao.TipoOpcao);
        Assert.Equal(ativoId, opcao.AtivoId);
        Assert.Equal("EXECUTADA", opcao.Situacao);
        Assert.Equal(500m, opcao.Quantidade);
        Assert.Equal(1.41m, opcao.PremioUnitario);
        Assert.Equal(500m, opcao.ValorExecucao);
        Assert.Null(opcao.PrecoMercadoAtual);
        Assert.Null(opcao.DataAtualizacaoCotacao);
        Assert.Equal(1, repository.Salvamentos);
    }

    [Fact]
    public async Task Atualizar_TickerDeOutroAtivo_UsaMapeamentoOficial()
    {
        var opcao = CriarOpcaoExecutada();
        var petr3 = CriarAtivo("PETR3");
        var petr4 = CriarAtivo("PETR4");
        var repository = new FakeRepository(opcao) { AtivosCadastrados = [petr3, petr4] };
        var handler = new AtualizarOperacaoOpcaoHandler(repository);
        await handler.HandleAsync(CriarCommand(opcao, "EXECUTADA")
            with { TickerOpcao = "PETRE450", TipoOpcao = "CALL" }, CancellationToken.None);
        Assert.Equal(petr4.Id, opcao.AtivoId);
        Assert.Same(petr4, opcao.Ativo);
        Assert.Equal(1, repository.Salvamentos);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Atualizar_AtivoAusenteOuAmbiguo_NaoSalva(int quantidadeAtivos)
    {
        var opcao = CriarOpcaoExecutada();
        var repository = new FakeRepository(opcao) {
            AtivosCadastrados = quantidadeAtivos == 0 ? [] : [CriarAtivo("ITUB3"), CriarAtivo("ITUB4")]
        };
        var handler = new AtualizarOperacaoOpcaoHandler(repository);
        await Assert.ThrowsAsync<ArgumentException>(() => handler.HandleAsync(
            CriarCommand(opcao, "EXECUTADA") with { TickerOpcao = "ITUBE450", TipoOpcao = "CALL" }, CancellationToken.None));
        Assert.Equal("VALEX790", opcao.TickerOpcao);
        Assert.Equal(0, repository.Salvamentos);
    }

    [Theory]
    [InlineData("", "PUT")]
    [InlineData("VALEX@790", "PUT")]
    [InlineData("VALEX790", "OUTRO")]
    public async Task Atualizar_IdentificacaoInvalida_NaoSalva(string ticker, string tipo)
    {
        var opcao = CriarOpcaoExecutada();
        var repository = new FakeRepository(opcao);
        var handler = new AtualizarOperacaoOpcaoHandler(repository);
        await Assert.ThrowsAsync<ArgumentException>(() => handler.HandleAsync(
            CriarCommand(opcao, "EXECUTADA") with { TickerOpcao = ticker, TipoOpcao = tipo }, CancellationToken.None));
        Assert.Equal("VALEX790", opcao.TickerOpcao);
        Assert.Equal("PUT", opcao.TipoOpcao);
        Assert.Equal(0, repository.Salvamentos);
    }

    private static Ativo CriarAtivo(string ticker)
    {
        var classe = new ClasseAtivo("RENDA_VARIAVEL", "Renda Variável");
        return new Ativo(new Ticker(ticker), ticker, new TipoAtivo("ACAO", "Ação", classe));
    }

    [Fact]
    public async Task Excluir_DeveRemoverESalvar()
    {
        var opcao = CriarOpcao();
        var repository = new FakeRepository(opcao);
        var handler = new ExcluirOperacaoOpcaoHandler(repository);

        await handler.HandleAsync(opcao.Id, CancellationToken.None);

        Assert.True(repository.Excluida);
        Assert.Equal(1, repository.Salvamentos);
    }

    [Fact]
    public async Task Excluir_Inexistente_DeveFalhar()
    {
        var handler = new ExcluirOperacaoOpcaoHandler(new FakeRepository());

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => handler.HandleAsync(Guid.NewGuid(), CancellationToken.None));
    }

    private static AtualizarOperacaoOpcaoCommand CriarCommand(
        OperacaoOpcao opcao,
        string situacao = "ABERTA",
        DateTime? dataFinalizacao = null,
        decimal? precoRecompra = null,
        decimal? valorExecucao = null,
        decimal? resultadoInformado = null) =>
        new(
            opcao.Id,
            opcao.DataOperacao,
            opcao.Vencimento,
            opcao.Strike,
            opcao.Contratos,
            opcao.Quantidade,
            opcao.PremioUnitario,
            opcao.Taxas,
            situacao,
            dataFinalizacao,
            precoRecompra,
            valorExecucao,
            resultadoInformado);

    private static OperacaoOpcao CriarOpcaoExecutada()
    {
        var opcao = CriarOpcao();
        opcao.MarcarExercida(500m);
        return opcao;
    }

    private static OperacaoOpcao CriarOpcao()
    {
        var classe = new ClasseAtivo("RENDA_VARIAVEL", "Renda Variável");
        var tipo = new TipoAtivo("ACAO", "Ação", classe);
        var ativo = new Ativo(new Ticker("VALE3"), "Vale", tipo);

        return new OperacaoOpcao(
            new Investidor("Silvio"),
            ativo,
            "VALEX790",
            "PUT",
            "VENDA",
            new DateTime(2026, 9, 1),
            new DateTime(2026, 10, 16),
            79m,
            5,
            500,
            1.41m,
            5m);
    }

    private sealed class FakeRepository : IOperacaoOpcaoCrudRepository
    {
        private readonly OperacaoOpcao? _opcao;
        public IReadOnlyList<Ativo> AtivosCadastrados { get; set; } = [];
        public Task<IReadOnlyList<Ativo>> ListarAtivosAsync(CancellationToken cancellationToken) =>
            Task.FromResult(AtivosCadastrados);
        public Investidor? InvestidorDestino { get; set; }
        public int Salvamentos { get; private set; }
        public bool Excluida { get; private set; }

        public FakeRepository(OperacaoOpcao? opcao = null) => _opcao = opcao;

        public Task<OperacaoOpcao?> ObterPorIdAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult(_opcao?.Id == id ? _opcao : null);

        public Task<Investidor?> ObterInvestidorPorIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(InvestidorDestino?.Id == id ? InvestidorDestino : null);

        public Task SalvarAlteracoesAsync(CancellationToken cancellationToken)
        {
            Salvamentos++;
            return Task.CompletedTask;
        }

        public void Excluir(OperacaoOpcao operacaoOpcao) => Excluida = true;
    }
}
