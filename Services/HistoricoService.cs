using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Limpador_USB.Models;

namespace Limpador_USB.Services;

public sealed class HistoricoService
{
    private static readonly Encoding Utf8Bom = new UTF8Encoding(true);
    public string Caminho { get; }
    public HistoricoService(string? pasta = null) => Caminho = Path.Combine(pasta ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Limpador_USB"), "historico.csv");

    private static string Campo(string valor) => "\"" + valor.Replace('\r', ' ').Replace('\n', ' ').Replace(';', ' ').Replace("\"", "\"\"") + "\"";

    public async Task RegistrarAsync(UsbDisk disco, string modo, bool sucesso, bool automatico, DateTime agora)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Caminho)!);
        if (!File.Exists(Caminho))
            await File.WriteAllTextAsync(Caminho, "data;hora;modelo;serie;tamanho_gb;modo;resultado;automatico\r\n", Utf8Bom);
        var linha = string.Join(';', agora.ToString("yyyy-MM-dd"), agora.ToString("HH:mm:ss"),
            Campo(disco.FriendlyName), Campo(disco.SerialNumber), disco.SizeGB.ToString(CultureInfo.InvariantCulture),
            modo, sucesso ? "sucesso" : "falha", automatico ? "sim" : "não") + "\r\n";
        await File.AppendAllTextAsync(Caminho, linha, Utf8Bom);
    }

    public async Task<int> ContarSucessosAsync(DateTime hoje)
    {
        try
        {
            var lines = await File.ReadAllLinesAsync(Caminho);
            var prefixo = hoje.ToString("yyyy-MM-dd") + ";";
            return lines.Skip(1).Count(l => l.StartsWith(prefixo, StringComparison.Ordinal) &&
                (l.EndsWith(";sucesso;sim", StringComparison.Ordinal) ||
                 l.EndsWith(";sucesso;não", StringComparison.Ordinal)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return 0; }
    }
}
