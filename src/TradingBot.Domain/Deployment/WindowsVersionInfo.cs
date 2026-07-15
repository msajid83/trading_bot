using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Deployment;

/// <summary>The Windows version the platform is currently running on, expressed the same way
/// <see cref="System.Environment.OSVersion"/> reports it (major/minor/build, not a marketing name
/// — "Windows 10" and "Windows 11" both report major version 10; only the build number tells them
/// apart).</summary>
public sealed record WindowsVersionInfo
{
    private WindowsVersionInfo(int major, int minor, int build)
    {
        Major = major;
        Minor = minor;
        Build = build;
    }

    public int Major { get; }

    public int Minor { get; }

    public int Build { get; }

    public static WindowsVersionInfo Create(int major, int minor, int build)
    {
        Guard.AgainstNegative(major, nameof(major));
        Guard.AgainstNegative(minor, nameof(minor));
        Guard.AgainstNegative(build, nameof(build));

        return new WindowsVersionInfo(major, minor, build);
    }

    /// <summary>Compares (Major, Minor, Build) lexicographically, the same ordering Windows itself
    /// uses to decide feature/API availability.</summary>
    public int CompareTo(WindowsVersionInfo other)
    {
        Guard.AgainstNull(other, nameof(other));

        int majorComparison = Major.CompareTo(other.Major);
        if (majorComparison != 0)
        {
            return majorComparison;
        }

        int minorComparison = Minor.CompareTo(other.Minor);
        return minorComparison != 0 ? minorComparison : Build.CompareTo(other.Build);
    }

    public override string ToString() => $"{Major}.{Minor}.{Build}";
}
