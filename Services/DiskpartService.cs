using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Limpador_USB.Services
{
    public class DiskpartService
    {
        public static List<string> BuildDiskpartCommands(
            int diskNumber, 
            string mode, 
            string fsType = "NTFS", 
            string label = "FORMATADO",
            string customLetter = "Automática")
        {
            if (mode is not ("clean_only" or "format_quick")) throw new ArgumentException("Modo inválido.", nameof(mode));
            if (fsType is not ("NTFS" or "exFAT" or "FAT32")) throw new ArgumentException("Sistema de arquivos inválido.", nameof(fsType));
            if (customLetter != "Automática" && !(customLetter.Length == 2 && customLetter[0] is >= 'D' and <= 'Z' && customLetter[1] == ':'))
                throw new ArgumentException("Letra inválida.", nameof(customLetter));
            string safeLabel = new string(label.Where(c => !char.IsControl(c) && c != '"').ToArray()).Trim();
            if (safeLabel.Length > 32) safeLabel = safeLabel.Substring(0, 32);
            if (string.IsNullOrEmpty(safeLabel)) safeLabel = "FORMATADO";

            var commands = new List<string>
            {
                $"select disk {diskNumber}",
                "clean"
            };

            if (mode == "clean_only") return commands;

            commands.Add("convert gpt");
            commands.Add("create partition primary");
            commands.Add($"format fs={fsType.ToLower()} quick label=\"{safeLabel}\"");
            
            if (!string.IsNullOrEmpty(customLetter) && customLetter != "Automática")
            {
                string letterOnly = customLetter.Replace(":", "").Trim().ToLower();
                if (!string.IsNullOrEmpty(letterOnly))
                {
                    commands.Add($"assign letter={letterOnly}");
                }
                else
                {
                    commands.Add("assign");
                }
            }
            else
            {
                commands.Add("assign");
            }

            return commands;
        }

        public static async Task<(bool success, string output)> ExecuteDiskpartAsync(List<string> scriptLines)
        {
            return await Task.Run(async () =>
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                var oem = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                string tempFile = Path.Combine(Path.GetTempPath(), $"diskpart_script_{Guid.NewGuid():N}.txt");
                try
                {
                    File.WriteAllLines(tempFile, scriptLines, oem);

                    var psi = new ProcessStartInfo
                    {
                        FileName = "diskpart",
                        Arguments = $"/s \"{tempFile}\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = oem,
                        StandardErrorEncoding = oem
                    };

                    using var process = Process.Start(psi);
                    if (process == null) return (false, "Falha ao iniciar diskpart.");

                    var stdout = process.StandardOutput.ReadToEndAsync();
                    var stderr = process.StandardError.ReadToEndAsync();
                    await process.WaitForExitAsync();

                    string fullOutput = ((await stdout) + "\n" + (await stderr)).Trim();
                    return (process.ExitCode == 0, fullOutput);
                }
                finally
                {
                    if (File.Exists(tempFile))
                    {
                        try { File.Delete(tempFile); } catch { }
                    }
                }
            });
        }

        public static string SaveErrorLog(string content)
        {
            string logDir = Path.Combine(Environment.GetEnvironmentVariable("TEMP") ?? ".", "Limpador_USB_logs");
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, $"diskpart_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.log");
            File.WriteAllText(logPath, content, Encoding.UTF8);
            return logPath;
        }
    }
}
