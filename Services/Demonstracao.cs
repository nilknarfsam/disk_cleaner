using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Limpador_USB.Models;

namespace Limpador_USB.Services;

// Fonte e executor falsos. Nenhum método desta classe consulta hardware ou persiste dados.
public sealed class Demonstracao
{
    private static readonly EstadoPosto[] Sequencia =
    [
        EstadoPosto.Aguardando, EstadoPosto.Detectado, EstadoPosto.Contagem,
        EstadoPosto.Limpando, EstadoPosto.Concluido, EstadoPosto.VariosDiscos,
        EstadoPosto.Erro, EstadoPosto.Ignorado
    ];
    private int _indice = -1;
    private int _contagem = 5;
    public string? EstadoFixo { get; }
    public bool Congelada => EstadoFixo != null;
    private Demonstracao(string? estadoFixo) => EstadoFixo = estadoFixo;

    public static Demonstracao? Criar(IEnumerable<string> argumentos)
    {
        var arg = argumentos.FirstOrDefault(a => a.Equals("--demonstracao", StringComparison.OrdinalIgnoreCase) ||
            a.StartsWith("--demonstracao=", StringComparison.OrdinalIgnoreCase));
        if (arg == null) return null;
        var estado = arg.Contains('=') ? arg[(arg.IndexOf('=') + 1)..] : null;
        if (estado != null && !Enum.TryParse<EstadoPosto>(estado, true, out _) &&
            !estado.Equals("DetectadoPendrive", StringComparison.OrdinalIgnoreCase) &&
            !estado.Equals("Configuracoes", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Estado de demonstração desconhecido: {estado}");
        return new Demonstracao(estado);
    }

    public Func<Task<List<UsbDisk>>> FonteDiscos => () => Task.FromResult(new List<UsbDisk> { DiscoFalso() });
    public Func<IReadOnlyList<string>, Task<(bool success, string output)>> Executor =>
        _ => Task.FromResult((true, "Demonstração: nenhuma limpeza executada."));

    public static UsbDisk DiscoFalso(bool pendrive = false) => new()
    {
        Number = 7, BusType = "USB", FriendlyName = "ASMT 2115 USB 3.0 to SATA Bridge SCSI Disk Device",
        SerialNumber = "WD-WXK1A2B3C4D5E6F7G8", SizeBytes = 1_000_204_886_016,
        DriveLetters = "E:, F:, G:", MediaType = pendrive ? "Removable media other than floppy" : "Fixed hard disk media"
    };

    public static Configuracao ConfiguracaoFalsa => new()
    {
        Modo = "format_quick", SistemaArquivos = "exFAT", Rotulo = "BACKUP_FABRICA_LINHA_01_2026_SSD",
        Letra = "Automática"
    };

    public static string CaminhoLogFalso => Path.Combine(Path.GetTempPath(), "Limpador_USB_logs",
        "diskpart_20261208_143512_0123456789abcdef0123456789abcdef.log");

    public void MostrarFixo(PostoLimpeza posto)
    {
        var pendrive = EstadoFixo?.Equals("DetectadoPendrive", StringComparison.OrdinalIgnoreCase) == true;
        var estado = pendrive ? EstadoPosto.Detectado :
            EstadoFixo?.Equals("Configuracoes", StringComparison.OrdinalIgnoreCase) == true ? EstadoPosto.Aguardando :
            Enum.Parse<EstadoPosto>(EstadoFixo!, true);
        posto.MostrarDemonstracao(estado, estado is EstadoPosto.Aguardando or EstadoPosto.VariosDiscos ? null : DiscoFalso(pendrive),
            estado == EstadoPosto.Erro ? "FAT32 não aceita disco maior que 32 GB; mude nas Configurações" : "");
    }

    public void Avancar(PostoLimpeza posto)
    {
        if (posto.Estado == EstadoPosto.Contagem && _contagem > 1)
        {
            _contagem--;
            posto.MostrarDemonstracao(EstadoPosto.Contagem, DiscoFalso());
            posto.DefinirSegundosDemonstracao(_contagem);
            return;
        }
        _indice = (_indice + 1) % Sequencia.Length;
        _contagem = 5;
        var estado = Sequencia[_indice];
        posto.MostrarDemonstracao(estado, estado is EstadoPosto.Aguardando or EstadoPosto.VariosDiscos ? null : DiscoFalso(),
            estado == EstadoPosto.Erro ? "FAT32 não aceita disco maior que 32 GB; mude nas Configurações" : "");
    }
}
