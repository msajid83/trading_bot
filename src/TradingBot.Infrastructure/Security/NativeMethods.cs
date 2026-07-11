using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TradingBot.Infrastructure.Security;

/// <summary>Raw Win32 interop surface. Kept to a single P/Invoke used only by
/// <see cref="Win32LogonInvoker"/> — nothing else in this project talks to native code
/// directly.</summary>
internal static partial class NativeMethods
{
    internal const int Logon32LogonNetwork = 3;
    internal const int Logon32ProviderDefault = 0;

    [LibraryImport("advapi32.dll", EntryPoint = "LogonUserW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool LogonUser(
        string username,
        string? domain,
        string password,
        int logonType,
        int logonProvider,
        out SafeAccessTokenHandle token);
}
