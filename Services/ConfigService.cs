using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace Limpador_USB.Services;

public sealed class Configuracao
{
    public string Modo { get; set; } = "clean_only";
    public string SistemaArquivos { get; set; } = "NTFS";
    public string Rotulo { get; set; } = "FORMATADO";
    public string Letra { get; set; } = "Automática";

    public void Normalizar()
    {
        if (Modo is not ("clean_only" or "format_quick")) Modo = "clean_only";
        if (SistemaArquivos is not ("NTFS" or "exFAT" or "FAT32")) SistemaArquivos = "NTFS";
        Rotulo = string.IsNullOrWhiteSpace(Rotulo) ? "FORMATADO" : Rotulo.Trim();
        if (Rotulo.Length > 32) Rotulo = Rotulo[..32];
        if (Letra != "Automática" && !(Letra?.Length == 2 && Letra[0] is >= 'D' and <= 'Z' && Letra[1] == ':'))
            Letra = "Automática";
    }
}

public sealed class ConfigService
{
    public string Caminho { get; }
    public ConfigService(string? pasta = null) => Caminho = Path.Combine(pasta ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Limpador_USB"), "config.json");

    public async Task<Configuracao> LerAsync()
    {
        try
        {
            var config = JsonSerializer.Deserialize<Configuracao>(await File.ReadAllTextAsync(Caminho)) ?? new();
            config.Normalizar();
            return config;
        }
        catch (Exception) { return new(); }
    }

    public async Task SalvarAsync(Configuracao config)
    {
        config.Normalizar();
        Directory.CreateDirectory(Path.GetDirectoryName(Caminho)!);
        await File.WriteAllTextAsync(Caminho, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
    }
}
