using System.Net;
using System.Text;
using System.Text.Json;
using Investimentos.Api.AssistenteIa;
using Investimentos.Domain.Entities;
using Investimentos.Domain.Usuarios;
using Investimentos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Investimentos.Api.Tests;

public class EnvioRelatorioIaTests
{
    private const string Remetente = "Aportiva <relatorios@email.aportiva.com.br>";

    [Fact]
    public async Task ReenvioUsaRemetenteVerificadoEPreservaConteudoIndividualSemChamarIA()
    {
        await using var teste = await CriarAsync(Remetente);
        var resultado = await teste.Service.ReenviarRelatorioAsync(teste.Relatorio.Id, default);
        Assert.Equal(2, resultado.Enviados);
        Assert.Equal(0, resultado.Falhas);
        Assert.Empty(resultado.Erros);
        Assert.All(teste.Fonte.Envios, x => Assert.Equal(Remetente, x.From));
        var individual = Assert.Single(teste.Fonte.Envios, x => x.To == "lucas@example.test");
        Assert.Contains("Carteira individual de exemplo", individual.Text);
        Assert.DoesNotContain("Consolidado privado", individual.Text);
        Assert.Equal(2, await teste.Db.RelatoriosDiariosIa.CountAsync());
    }

    [Fact]
    public async Task Reenvio403InformaNomeEMotivoSemContarComoEnviado()
    {
        await using var teste = await CriarAsync(Remetente, recusarLucas: true);
        var resultado = await teste.Service.ReenviarRelatorioAsync(teste.Relatorio.Id, default);
        Assert.Equal(1, resultado.Enviados);
        Assert.Equal(1, resultado.Falhas);
        Assert.Equal(0, resultado.SemRelatorio);
        var erro = Assert.Single(resultado.Erros);
        Assert.Contains("Lucas", erro);
        Assert.Contains("403", erro);
        Assert.Contains("validation_error", erro);
    }

    [Fact]
    public async Task RemetenteDeTesteNaoDisparaRequestsAosInvestidores()
    {
        await using var teste = await CriarAsync("Investimentos <onboarding@resend.dev>");
        var resultado = await teste.Service.ReenviarRelatorioAsync(teste.Relatorio.Id, default);
        Assert.Equal(0, resultado.Enviados);
        Assert.Equal(2, resultado.Falhas);
        Assert.Empty(teste.Fonte.Envios);
        Assert.All(resultado.Erros, x => Assert.Contains("remetente de testes", x));
        await Assert.ThrowsAsync<ConfiguracaoEmailRelatorioException>(() =>
            teste.Service.GerarEEnviarManualAdminAsync(DateTime.Today, default));
        Assert.Empty(teste.Fonte.Envios);
    }

    [Fact]
    public async Task FalhaManualPreservaRelatorioMasNaoRetornaSucessoSilencioso()
    {
        await using var teste = await CriarAsync(Remetente, recusarLucas: true);
        var erro = await Assert.ThrowsAsync<FalhaEnvioRelatorioIaException>(() =>
            teste.Service.EnviarRelatorioManualAsync(teste.Relatorio, default));
        Assert.Equal(teste.Relatorio.Id, erro.RelatorioId);
        Assert.Contains("Lucas", erro.Message);
        Assert.Contains("403", erro.Message);
        Assert.Contains("Reenviar e-mails", erro.Message);
        Assert.NotNull(await teste.Db.RelatoriosDiariosIa.FindAsync(teste.Relatorio.Id));
        Assert.All(await teste.Db.Usuarios.ToListAsync(), x => Assert.Null(x.UltimoEnvioRelatorioIa));
        Assert.Equal(2, teste.Fonte.Envios.Count);
    }

    [Fact]
    public async Task EnvioManualAceitoNaoConsomeAgendaSemanal()
    {
        await using var teste = await CriarAsync(Remetente);
        var relatorio = await teste.Service.EnviarRelatorioManualAsync(teste.Relatorio, default);
        Assert.Equal(teste.Relatorio.Id, relatorio.Id);
        Assert.Equal(2, teste.Fonte.Envios.Count);
        Assert.All(await teste.Db.Usuarios.ToListAsync(), x => Assert.Null(x.UltimoEnvioRelatorioIa));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("email-invalido")]
    [InlineData("Investimentos <ONBOARDING@RESEND.DEV>")]
    public void ValidaRemetenteAntesDoEnvio(string? remetente)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["EMAIL_FROM"] = remetente }).Build();
        Assert.Throws<ConfiguracaoEmailRelatorioException>(() => RemetenteRelatorioIa.Obter(config));
    }

    private static async Task<ContextoTeste> CriarAsync(string remetente, bool recusarLucas = false)
    {
        var db = new InvestimentosDbContext(new DbContextOptionsBuilder<InvestimentosDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var investidor = new Investidor("Lucas");
        var admin = Usuario.CriarAdmin("Administrador", "admin@example.test", "hash-teste");
        admin.ConfigurarRelatorioIa(null, true, "SEMANAL");
        var usuario = new Usuario("Lucas", "lucas@example.test", "hash-teste");
        usuario.Aprovar(admin.Id);
        usuario.ConfigurarRelatorioIa(null, true, "SEMANAL");
        usuario.DefinirInvestidores([investidor.Id]);
        db.Investidores.Add(investidor);
        db.Usuarios.AddRange(admin, usuario);
        var data = new DateTime(2026, 11, 30);
        var relatorio = new RelatorioDiarioIa(data, "Consolidado privado de todas as carteiras", "teste", "TODOS");
        db.RelatoriosDiariosIa.AddRange(relatorio,
            new RelatorioDiarioIa(data, "Carteira individual de exemplo", "teste", "INVESTIDOR", investidor.Id));
        await db.SaveChangesAsync();
        var fonte = new FonteTeste(recusarLucas);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["EMAIL_FROM"] = remetente, ["RESEND_API_KEY"] = "chave-de-teste"
        }).Build();
        var service = new AssistenteIaService(db, null!, fonte, config, null!, NullLogger<AssistenteIaService>.Instance);
        return new ContextoTeste(db, fonte, service, relatorio);
    }

    private sealed record ContextoTeste(InvestimentosDbContext Db, FonteTeste Fonte, AssistenteIaService Service, RelatorioDiarioIa Relatorio) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private sealed class FonteTeste(bool recusarLucas) : HttpMessageHandler, IHttpClientFactory
    {
        public List<(string From, string To, string Text)> Envios { get; } = [];
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("https://api.resend.com/emails", request.RequestUri!.AbsoluteUri);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var to = json.RootElement.GetProperty("to")[0].GetString()!;
            Envios.Add((json.RootElement.GetProperty("from").GetString()!, to, json.RootElement.GetProperty("text").GetString()!));
            var falha = recusarLucas && to == "lucas@example.test";
            return new HttpResponseMessage(falha ? HttpStatusCode.Forbidden : HttpStatusCode.OK) {
                Content = new StringContent(falha ? "{\"name\":\"validation_error\",\"message\":\"Sender rejected\"}" : "{\"id\":\"email-teste\"}", Encoding.UTF8, "application/json")
            };
        }
    }
}
