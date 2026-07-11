using System.Reflection;

namespace TradingBot.Application.Configuration;

/// <summary>
/// Defense-in-depth check run before any configuration export: reflects over the DTO type and
/// throws if any public property name looks like it could hold a credential. The export DTOs in
/// this stage have no such fields by design, so this should never fire — its purpose is to turn
/// a future accidental addition of, say, an "ApiKey" property onto an export DTO into an
/// immediate, loud failure instead of a silent credential leak in an exported settings file
/// (docs_governance/05_Security_Standards.md: "no credentials in ... config exports").
/// </summary>
public static class SecretFreeGuard
{
    private static readonly string[] ForbiddenSubstrings =
    [
        "key", "secret", "token", "password", "credential", "apikey", "privatekey",
    ];

    public static void AssertSecretFree<T>()
    {
        PropertyInfo[] properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        foreach (PropertyInfo property in properties)
        {
            string lowerName = property.Name.ToLowerInvariant();

            foreach (string forbidden in ForbiddenSubstrings)
            {
                if (lowerName.Contains(forbidden, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Refusing to export {typeof(T).Name}: property '{property.Name}' looks like it could " +
                        "hold a credential. Configuration export must never carry secrets.");
                }
            }
        }
    }
}
