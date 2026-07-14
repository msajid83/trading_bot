using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using TradingBot.Application.Security;

namespace TradingBot.Infrastructure.Security;

/// <summary>
/// <see cref="IMachineIdentityProvider"/> backed by Windows' own per-installation
/// <c>MachineGuid</c> (<c>HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid</c>) — a value Windows
/// itself generates once at OS installation and never changes for the lifetime of that installation,
/// making it a stable binding target unaffected by a machine being renamed. Falls back to
/// <see cref="Environment.MachineName"/> only if the registry value cannot be read (e.g. a locked-down
/// environment); either way the raw value is SHA-256 hashed before being returned, so the opaque id
/// this provider hands out never leaks the underlying installation GUID or hostname verbatim.
/// </summary>
public sealed class MachineIdentityProvider : IMachineIdentityProvider
{
    private const string MachineGuidRegistryPath = @"SOFTWARE\Microsoft\Cryptography";
    private const string MachineGuidValueName = "MachineGuid";

    public string GetMachineId()
    {
        string raw = TryReadMachineGuid() ?? Environment.MachineName;
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexStringLower(hash);
    }

    private static string? TryReadMachineGuid()
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(MachineGuidRegistryPath);
            return key?.GetValue(MachineGuidValueName) as string;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }
}
