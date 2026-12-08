using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Limpador_USB.Models;

namespace Limpador_USB.Services;

public static class DiskService
{
    public static bool IsDiskEligible(UsbDisk d) =>
        string.Equals(d.BusType, "USB", StringComparison.OrdinalIgnoreCase) &&
        !d.IsBoot && !d.IsSystem && !d.IsReadOnly && !d.IsOffline;

    public static List<string> GetAvailableDriveLetters()
    {
        var used = DriveInfo.GetDrives().Select(d => char.ToUpperInvariant(d.Name[0])).ToHashSet();
        var result = new List<string> { "Automática" };
        for (char c = 'D'; c <= 'Z'; c++) if (!used.Contains(c)) result.Add($"{c}:");
        return result;
    }

    public static Task ForceDismountVolumesAsync(int number) => Task.Run(async () =>
    {
        // Best effort; a falha de desmontagem não libera a revalidação posterior.
        var script = $"Get-Partition -DiskNumber {number} -ErrorAction SilentlyContinue | Get-Volume -ErrorAction SilentlyContinue | Dismount-Volume -Confirm:$false -ErrorAction SilentlyContinue";
        try
        {
            using var process = Process.Start(new ProcessStartInfo("powershell")
            {
                ArgumentList = { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script },
                UseShellExecute = false, CreateNoWindow = true
            });
            if (process == null) return;
            using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException) { try { process.Kill(); } catch (InvalidOperationException) { } }
        }
        catch (Exception) { /* Desmontagem é tentativa; a revalidação continua obrigatória. */ }
    });

    public static Task<List<UsbDisk>> GetUsbDisksAsync() => Task.Run(async () =>
    {
        const string script = @"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
$media = @{}
try {
    Get-CimInstance Win32_DiskDrive -ErrorAction Stop | ForEach-Object { if ($null -ne $_.Index) { $media[[int]$_.Index] = $_.MediaType } }
} catch { $media = @{} }
$result = @(Get-Disk -ErrorAction Stop | Where-Object {
    $_.BusType -eq 'USB' -and -not $_.IsBoot -and -not $_.IsSystem -and -not $_.IsReadOnly -and -not $_.IsOffline
} | ForEach-Object {
    $d = $_
    $letters = @(Get-Partition -DiskNumber $d.Number -ErrorAction SilentlyContinue |
        Where-Object DriveLetter | ForEach-Object { [string]$_.DriveLetter + ':' }) -join ', '
    [PSCustomObject]@{
        Number = [int]$d.Number
        FriendlyName = [string]$d.FriendlyName
        SerialNumber = [string]$d.SerialNumber
        BusType = [string]$d.BusType
        MediaType = [string]$media[[int]$d.Number]
        Size = [long]$d.Size
        DriveLetters = $letters
        IsBoot = [bool]$d.IsBoot
        IsSystem = [bool]$d.IsSystem
        IsReadOnly = [bool]$d.IsReadOnly
        IsOffline = [bool]$d.IsOffline
    }
})
ConvertTo-Json -InputObject $result -Depth 3 -Compress
";
        using var process = Process.Start(new ProcessStartInfo("powershell")
        {
            ArgumentList = { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script },
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false, CreateNoWindow = true
        }) ?? throw new InvalidOperationException("Não foi possível consultar os discos.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(); throw new TimeoutException("Consulta de discos demorou demais."); }
        var output = await stdout;
        if (process.ExitCode != 0) throw new InvalidOperationException($"Falha ao consultar discos: {await stderr}");
        using var doc = JsonDocument.Parse(output);
        if (doc.RootElement.ValueKind == JsonValueKind.Null) return new List<UsbDisk>();
        var elements = doc.RootElement.ValueKind == JsonValueKind.Array
            ? doc.RootElement.EnumerateArray().ToList() : new List<JsonElement> { doc.RootElement };
        return elements.Select(e => new UsbDisk
        {
            Number = e.GetProperty("Number").GetInt32(),
            FriendlyName = e.GetProperty("FriendlyName").GetString() ?? "",
            SerialNumber = e.GetProperty("SerialNumber").GetString() ?? "",
            BusType = e.GetProperty("BusType").GetString() ?? "",
            MediaType = e.GetProperty("MediaType").GetString() ?? "",
            SizeBytes = e.GetProperty("Size").GetInt64(),
            DriveLetters = string.IsNullOrWhiteSpace(e.GetProperty("DriveLetters").GetString()) ? "-" : e.GetProperty("DriveLetters").GetString()!,
            IsBoot = e.GetProperty("IsBoot").GetBoolean(), IsSystem = e.GetProperty("IsSystem").GetBoolean(),
            IsReadOnly = e.GetProperty("IsReadOnly").GetBoolean(), IsOffline = e.GetProperty("IsOffline").GetBoolean()
        }).Where(IsDiskEligible).OrderBy(d => d.Number).ToList();
    });
}
