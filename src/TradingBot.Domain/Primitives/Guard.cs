namespace TradingBot.Domain.Primitives;

/// <summary>
/// Fail-fast argument validation helpers shared across the domain model's value object and
/// entity factories. Violations are structural (caller passed a bad argument) and therefore
/// throw the standard .NET argument exceptions rather than a <see cref="DomainException"/>,
/// which is reserved for business-rule violations on already-valid data.
/// </summary>
public static class Guard
{
    public static string AgainstNullOrWhiteSpace(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value must not be null or whitespace.", paramName);
        }

        return value;
    }

    public static decimal AgainstNegative(decimal value, string paramName)
    {
        if (value < 0m)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must not be negative.");
        }

        return value;
    }

    public static decimal AgainstNegativeOrZero(decimal value, string paramName)
    {
        if (value <= 0m)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must be strictly positive.");
        }

        return value;
    }

    public static int AgainstNegativeOrZero(int value, string paramName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must be strictly positive.");
        }

        return value;
    }

    public static decimal AgainstOutOfRange(decimal value, decimal minInclusive, decimal maxInclusive, string paramName)
    {
        if (value < minInclusive || value > maxInclusive)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                value,
                $"Value must be between {minInclusive} and {maxInclusive} inclusive.");
        }

        return value;
    }

    public static T AgainstNull<T>(T? value, string paramName)
        where T : class
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }

        return value;
    }

    public static Guid AgainstEmptyGuid(Guid value, string paramName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("Value must not be an empty GUID.", paramName);
        }

        return value;
    }
}
