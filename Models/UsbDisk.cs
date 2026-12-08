using System;

namespace Limpador_USB.Models;

public class UsbDisk
{
    public int Number { get; set; }
    public string FriendlyName { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string BusType { get; set; } = string.Empty;
    public string MediaType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public double SizeGB => Math.Round((double)SizeBytes / (1024 * 1024 * 1024), 2);
    public string DriveLetters { get; set; } = "-";
    public bool IsBoot { get; set; }
    public bool IsSystem { get; set; }
    public bool IsOffline { get; set; }
    public bool IsReadOnly { get; set; }
    public string Identidade => string.IsNullOrWhiteSpace(SerialNumber)
        ? $"{FriendlyName}|{SizeBytes}"
        : SerialNumber.Trim();
    public bool ElegivelAutomatico =>
        string.Equals(MediaType?.Trim(), "Fixed hard disk media", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(MediaType?.Trim(), "External hard disk media", StringComparison.OrdinalIgnoreCase);
    public bool MidiaRemovivel => MediaType?.Contains("Removable", StringComparison.OrdinalIgnoreCase) == true;
}
