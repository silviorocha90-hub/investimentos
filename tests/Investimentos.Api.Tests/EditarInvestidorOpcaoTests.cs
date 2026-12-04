using System.Text.Json;
using Investimentos.Application.Opcoes.AtualizarOperacaoOpcao;
using Investimentos.Application.Opcoes.ConsultarOpcoes;
using Investimentos.Domain.Entities;
using Investimentos.Domain.ValueObjects;
using Investimentos.Infrastructure.Persistence;
using Investimentos.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Investimentos.Api.Tests;

public class EditarInvestidorOpcaoTests
{
    [Theory]
    [InlineData("ABERTA")]
    [InlineData("EXECUTADA")]
    [InlineData("ENCERRADA")]
    [InlineData("EXPIRADA")]
    public async Task TransferenciaPersisteEMudaAConsultaPorInvestidor(string situacao)
    {
        var options = new DbContextOptionsBuilder<InvestimentosDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var origem = new Investidor("Silvio");
        var destino = new Investidor("Simone");
        var classe = new ClasseAtivo("RENDA_VARIAVEL", "Renda variável");
        var ativo = new Ativo(new Ticker("VALE3"), "Vale", new TipoAtivo("ACAO", "Ação", classe));
        var opcao = new OperacaoOpcao(origem, ativo, "VALEQ710", "PUT", "VENDA",
            new DateTime(2026, 10, 1), new DateTime(2027, 5, 21), 71m, 1, 100m, 2m, 5m);
        if (situacao == "EXECUTADA") opcao.MarcarExercida(7100m);
        if (situacao == "ENCERRADA") opcao.Encerrar(new DateTime(2026, 12, 4), 1m);
        if (situacao == "EXPIRADA") opcao.MarcarExpirada();
        opcao.AtualizarResultadoInformado(75m);
        opcao.AtualizarCotacaoMercado(3m, new DateTime(2026, 12, 4));

        await using (var db = new InvestimentosDbContext(options))
        {
            db.AddRange(opcao, destino);
            await db.SaveChangesAsync();
        }

        // Usa o mesmo contrato público recebido pelo PUT efetivo em Program.cs.
        var json = JsonSerializer.Serialize(new {
            dataOperacao = opcao.DataOperacao, vencimento = opcao.Vencimento,
            strike = opcao.Strike, contratos = opcao.Contratos,
            quantidade = opcao.Quantidade, premioUnitario = opcao.PremioUnitario,
            situacao, dataFinalizacao = opcao.DataFinalizacao,
            precoRecompraUnitario = opcao.PrecoRecompraUnitario,
            valorExecucao = opcao.ValorExecucao, resultadoInformado = opcao.ResultadoInformado,
            investidorId = destino.Id, tickerOpcao = "VALEE720", tipoOpcao = "CALL",
        });
        var request = JsonSerializer.Deserialize<AtualizarOperacaoOpcaoRequest>(json,
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(destino.Id, request.InvestidorId);

        await using (var db = new InvestimentosDbContext(options))
        {
            var handler = new AtualizarOperacaoOpcaoHandler(new OperacaoOpcaoCrudRepository(db));
            await handler.HandleAsync(new AtualizarOperacaoOpcaoCommand(opcao.Id,
                request.DataOperacao, request.Vencimento, request.Strike, request.Contratos,
                request.Quantidade, request.PremioUnitario, 0m, request.Situacao,
                request.DataFinalizacao, request.PrecoRecompraUnitario, request.ValorExecucao,
                request.ResultadoInformado, request.InvestidorId, request.TickerOpcao, request.TipoOpcao), default);
        }

        await using (var db = new InvestimentosDbContext(options))
        {
            var salva = await db.OperacoesOpcoes.SingleAsync();
            Assert.Equal(opcao.Id, salva.Id);
            Assert.Equal(destino.Id, salva.InvestidorId);
            Assert.Equal(situacao, salva.Situacao);
            Assert.Equal(5m, salva.Taxas);
            Assert.Equal(75m, salva.ResultadoInformado);
            Assert.Equal(opcao.ValorExecucao, salva.ValorExecucao);
            var consulta = new ConsultarOpcoesHandler(new OperacaoOpcaoRepository(db));
            Assert.Empty(await consulta.HandleAsync(origem.Id));
            var dto = Assert.Single(await consulta.HandleAsync(destino.Id));
            Assert.Equal(opcao.Id, dto.Id);
            Assert.Equal(destino.Id, dto.InvestidorId);
            Assert.Equal("VALEE720", dto.TickerOpcao);
            Assert.Equal("CALL", dto.TipoOpcao);
            Assert.Null(salva.PrecoMercadoAtual);
            Assert.Null(salva.DataAtualizacaoCotacao);
            Assert.Equal(100m, dto.Quantidade);
            Assert.Equal(2m, dto.PremioUnitario);
        }
    }
}
