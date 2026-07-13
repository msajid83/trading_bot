using TradingBot.Domain.SupplyChain;
using TradingBot.Infrastructure.SupplyChain;

namespace TradingBot.Infrastructure.Tests.SupplyChain;

public sealed class PackagePropsReaderTests
{
    private static string WritePropsFile(string content)
    {
        string path = Path.Combine(Path.GetTempPath(), $"TradingBotTests_{Guid.NewGuid():N}.props");
        File.WriteAllText(path, content);
        return path;
    }

    // ---- Normal ----

    [Fact]
    public void Read_ValidPropsFile_ReturnsEveryComponent()
    {
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha.Package" Version="1.2.3" />
                <PackageVersion Include="Beta.Package" Version="4.5.6" />
              </ItemGroup>
            </Project>
            """;
        string path = WritePropsFile(content);

        try
        {
            IReadOnlyList<PackageComponent> components = PackagePropsReader.Read(path);

            components.Should().BeEquivalentTo(
            [
                new PackageComponent("Alpha.Package", "1.2.3"),
                new PackageComponent("Beta.Package", "4.5.6"),
            ]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- Boundary ----

    [Fact]
    public void Read_NoPackageVersionElements_ReturnsEmpty()
    {
        const string content = "<Project><PropertyGroup /></Project>";
        string path = WritePropsFile(content);

        try
        {
            IReadOnlyList<PackageComponent> components = PackagePropsReader.Read(path);

            components.Should().BeEmpty();
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- Failure ----

    [Fact]
    public void Read_MissingFile_Throws()
    {
        Action act = () => PackagePropsReader.Read(Path.Combine(Path.GetTempPath(), $"NoSuchFile_{Guid.NewGuid():N}.props"));

        act.Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void Read_BlankPath_Throws()
    {
        Action act = () => PackagePropsReader.Read("   ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Read_MissingVersionAttribute_Throws()
    {
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha.Package" />
              </ItemGroup>
            </Project>
            """;
        string path = WritePropsFile(content);

        try
        {
            Action act = () => PackagePropsReader.Read(path);

            act.Should().Throw<InvalidDataException>();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Read_MalformedXml_Throws()
    {
        string path = WritePropsFile("<Project><ItemGroup>");

        try
        {
            Action act = () => PackagePropsReader.Read(path);

            act.Should().Throw<System.Xml.XmlException>();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
