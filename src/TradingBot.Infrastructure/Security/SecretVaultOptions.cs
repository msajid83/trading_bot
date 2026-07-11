namespace TradingBot.Infrastructure.Security;

/// <summary>
/// Where <see cref="DpapiSecretVault"/> stores its encrypted blobs. The default points at the
/// current Windows user's local application data folder, which — combined with DPAPI's
/// <c>CurrentUser</c> scope — means both "where the file lives" and "who can decrypt it" are
/// tied to the same Windows profile. Injectable so tests can point at an isolated temp
/// directory instead of the real user profile.
/// </summary>
public sealed class SecretVaultOptions
{
    public required string RootDirectory { get; init; }

    public static SecretVaultOptions Default { get; } = new()
    {
        RootDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TradingBot",
            "secrets"),
    };
}
