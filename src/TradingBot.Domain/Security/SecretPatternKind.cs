namespace TradingBot.Domain.Security;

public enum SecretPatternKind
{
    PemPrivateKey,
    AwsAccessKeyId,
    BearerToken,
    GenericAssignedSecret,
}
