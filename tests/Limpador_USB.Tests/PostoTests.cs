using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Limpador_USB.Models;
using Limpador_USB.Services;

namespace Limpador_USB.Tests;

public class PostoTests
{
    private static UsbDisk Disco(int n = 1, string serie = "ABC", string media = "Fixed hard disk media") => new()
    {
        Number = n, SerialNumber = serie, FriendlyName = "Teste", SizeBytes = 16L * 1024 * 1024 * 1024,
        BusType = "USB", MediaType = media
    };

    [Fact] public void UmDiscoManual() { var p = new PostoLimpeza(); p.ReceberPoll([Disco()]); Assert.Equal(EstadoPosto.Detectado, p.Estado); }
    [Fact] public void HdAutomatico() { var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]); Assert.Equal(EstadoPosto.Contagem, p.Estado); }
    [Theory]
    [InlineData("Fixed hard disk media", true)]
    [InlineData(" external HARD disk MEDIA ", true)]
    [InlineData("Removable Media")]
    [InlineData("Removable media other than floppy")]
    [InlineData("Format is unknown")]
    [InlineData("")]
    public void ApenasHdConhecidoEntraNoAutomatico(string media, bool esperado = false)
    {
        var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco(media: media)]);
        Assert.Equal(esperado ? EstadoPosto.Contagem : EstadoPosto.Detectado, p.Estado);
    }
    [Fact] public void DoisDiscosBloqueiam() { var p = new PostoLimpeza(); p.ReceberPoll([Disco(), Disco(2, "DEF")]); Assert.Equal(EstadoPosto.VariosDiscos, p.Estado); }
    [Fact] public void ContagemCancelaPorSegundoDiscoOuSumiço()
    {
        var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]);
        p.ReceberPoll([Disco(), Disco(2, "DEF")]); Assert.Equal(EstadoPosto.VariosDiscos, p.Estado);
        p.ReceberPoll([Disco()]); Assert.Equal(EstadoPosto.Contagem, p.Estado);
        p.ReceberPoll([]); Assert.Equal(EstadoPosto.Aguardando, p.Estado);
    }
    [Fact] public void MesmoDiscoNaoRepeteENovoDiscoDetecta()
    {
        var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]);
        for (int i = 0; i < 5; i++) p.Tique();
        p.Finalizar(true); p.ReceberPoll([Disco()]); Assert.Equal(EstadoPosto.Concluido, p.Estado);
        p.ReceberPoll([]); Assert.Equal(EstadoPosto.Aguardando, p.Estado);
        p.ReceberPoll([Disco(2, "DEF")]); Assert.Equal(EstadoPosto.Contagem, p.Estado);
    }
    [Fact] public void RevalidacaoExigeIdentidadeNumeroEExclusividade()
    {
        var p = new PostoLimpeza(); p.ReceberPoll([Disco()]); p.LimparManual();
        Assert.False(p.Revalidar([Disco(1, "DEF")]));
        Assert.False(p.Revalidar([Disco(2)]));
        Assert.False(p.Revalidar([Disco(), Disco(2, "DEF")]));
        Assert.False(p.Revalidar([new UsbDisk { Number = 1, SerialNumber = "ABC", BusType = "USB", IsSystem = true }]));
        Assert.True(p.Revalidar([Disco()]));
    }
    [Fact] public void SerieVaziaUsaNomeETamanho() { Assert.Equal("Teste|17179869184", Disco(serie: " ").Identidade); }
    [Fact] public void CleanOnlyGeraDoisComandos() { Assert.Equal(["select disk 7", "clean"], DiskpartService.BuildDiskpartCommands(7, "clean_only")); }
    [Fact] public void RotuloNaoInjetaOutroComando()
    {
        var commands = DiskpartService.BuildDiskpartCommands(7, "format_quick", label: "OK\r\nselect disk 0");
        Assert.Equal(6, commands.Count);
        Assert.DoesNotContain(commands, c => c.Contains('\n') || c.Contains('\r'));
    }
    [Fact] public void CancelarContagemIgnoraAteRetirar()
    {
        var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]);
        p.CancelarContagem(); p.ReceberPoll([Disco()]); Assert.Equal(EstadoPosto.Ignorado, p.Estado);
        p.ReceberPoll([]); p.ReceberPoll([]); p.ReceberPoll([Disco()]); Assert.Equal(EstadoPosto.Contagem, p.Estado);
    }
    [Fact] public void LigarAutomaticoComDiscoDetectadoIniciaCincoSegundos()
    {
        var p = new PostoLimpeza(); p.ReceberPoll([Disco()]); p.DefinirAutomatico(true);
        Assert.Equal(EstadoPosto.Contagem, p.Estado); Assert.Equal(5, p.SegundosRestantes);
        p.DefinirAutomatico(false); Assert.Equal(EstadoPosto.Detectado, p.Estado);
    }
    [Fact] public void AutomaticoNaoExecutaSeMediaFicarDesconhecida()
    {
        var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]);
        for (int i = 0; i < 5; i++) p.Tique();
        Assert.False(p.Revalidar([Disco(media: "")]));
    }
    [Fact] public void ErroVoltaSomenteAoManual() { var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]); for (int i=0;i<5;i++) p.Tique(); p.Finalizar(false,"erro"); p.TentarDeNovo(); Assert.Equal(EstadoPosto.Detectado,p.Estado); }
    [Fact] public void UmPollVazioNaoLiberaDiscoTratado()
    {
        var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]);
        for (int i = 0; i < 5; i++) p.Tique();
        p.Finalizar(true); p.ReceberPoll([]); p.ReceberPoll([Disco()]);
        Assert.NotEqual(EstadoPosto.Contagem, p.Estado);
        Assert.Equal(EstadoPosto.Ignorado, p.Estado);
    }
    [Fact] public void DoisPollsVaziosLiberamDiscoTratado()
    {
        var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]);
        for (int i = 0; i < 5; i++) p.Tique();
        p.Finalizar(true); p.ReceberPoll([]); p.ReceberPoll([]);
        Assert.Equal(EstadoPosto.Aguardando, p.Estado);
        p.ReceberPoll([Disco()]); Assert.Equal(EstadoPosto.Contagem, p.Estado);
    }
    [Fact] public void ErroPermaneceComOutroDiscoEAoTentarDeNovoPedeClique()
    {
        var p = new PostoLimpeza(); p.DefinirAutomatico(true); p.ReceberPoll([Disco()]);
        for (int i = 0; i < 5; i++) p.Tique();
        p.Finalizar(false, "O disco mudou");
        p.ReceberPoll([Disco(2, "DEF")]);
        Assert.Equal(EstadoPosto.Erro, p.Estado);
        Assert.Equal("O disco mudou", p.Erro);
        p.TentarDeNovo();
        Assert.Equal(EstadoPosto.Detectado, p.Estado);
        Assert.Equal("DEF", p.IdentidadeCapturada);
        Assert.False(p.OperacaoAutomatica);
    }
    [Fact] public void ErroSomeAposDoisPollsVazios()
    {
        var p = new PostoLimpeza(); p.ReceberPoll([Disco()]); p.LimparManual(); p.Finalizar(false, "erro");
        p.ReceberPoll([]); Assert.Equal(EstadoPosto.Erro, p.Estado);
        p.ReceberPoll([]); Assert.Equal(EstadoPosto.Aguardando, p.Estado);
    }
    [Fact] public void DetectadoAtualizaMidiaELetras()
    {
        var p = new PostoLimpeza(); p.ReceberPoll([Disco()]);
        var d = Disco(media: "Format is unknown"); d.DriveLetters = "E:, F:";
        p.ReceberPoll([d]);
        Assert.Same(d, p.Disco);
    }
    [Fact] public void IgnoradoMantemDadosDepoisDeVariosDiscos()
    {
        var p = new PostoLimpeza(); p.ReceberPoll([Disco()]); p.NaoLimpar();
        p.ReceberPoll([Disco(), Disco(2, "DEF")]); p.ReceberPoll([Disco()]);
        Assert.Equal(EstadoPosto.Ignorado, p.Estado);
        Assert.NotNull(p.Disco);
    }
    [Fact] public async Task DemonstracaoUsaFonteEExecutorFalsos()
    {
        var demo = Demonstracao.Criar(["--demonstracao=Erro"]);
        Assert.NotNull(demo);
        Assert.Single(await demo.FonteDiscos());
        Assert.True((await demo.Executor(["clean"])).success);
        Assert.Null(Demonstracao.Criar([]));
    }
}

public class PersistenciaTests
{
    [Fact] public async Task JsonInvalidoVoltaAoPadraoESemAutomatico()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "config.json"), "{inválido");
            var config = await new ConfigService(folder).LerAsync();
            Assert.Equal("clean_only", config.Modo);
            Assert.Equal("NTFS", config.SistemaArquivos);
            Assert.Equal("FORMATADO", config.Rotulo);
            Assert.Equal("Automática", config.Letra);
        }
        finally { Directory.Delete(folder, true); }
    }
    [Fact] public async Task AutomaticoDoJsonEIgnorado()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "config.json"), "{\"Modo\":\"format_quick\",\"Automatico\":true}");
            var config = await new ConfigService(folder).LerAsync();
            Assert.Equal("format_quick", config.Modo);
            Assert.Null(typeof(Configuracao).GetProperty("Automatico"));
            await new ConfigService(folder).SalvarAsync(config);
            Assert.DoesNotContain("Automatico", await File.ReadAllTextAsync(Path.Combine(folder, "config.json")));
        }
        finally { Directory.Delete(folder, true); }
    }
    [Fact] public async Task ContaApenasSucessosDeHoje()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var h = new HistoricoService(folder);
            await h.RegistrarAsync(new UsbDisk { FriendlyName = "A\r\nB;C" }, "clean_only", true, false, DateTime.Today);
            await h.RegistrarAsync(new UsbDisk(), "clean_only", true, true, DateTime.Today);
            await h.RegistrarAsync(new UsbDisk(), "clean_only", false, false, DateTime.Today);
            await h.RegistrarAsync(new UsbDisk(), "clean_only", true, true, DateTime.Today.AddDays(-1));
            Assert.Equal(2, await h.ContarSucessosAsync(DateTime.Today));
            Assert.DoesNotContain("A\r\nB", await File.ReadAllTextAsync(h.Caminho));
        }
        finally { Directory.Delete(folder, true); }
    }
    [Theory]
    [InlineData("{\"Letra\":null}")]
    [InlineData("{\"Modo\":null}")]
    public async Task CamposNulosVoltamAoPadrao(string json)
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "config.json"), json);
            var config = await new ConfigService(folder).LerAsync();
            Assert.Equal("clean_only", config.Modo);
            Assert.Equal("Automática", config.Letra);
        }
        finally { Directory.Delete(folder, true); }
    }
}
