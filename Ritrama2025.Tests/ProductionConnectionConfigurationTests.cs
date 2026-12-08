using FluentAssertions;
using Xunit;

namespace Ritrama2025.Tests;

[Trait("Categoria", "Unit")]
public class ProductionConnectionConfigurationTests
{
    [Fact]
    public void TryValidateProductionConnection_AcceptsOnlyTheConfiguredProductionDatabase()
    {
        const string connectionString =
            "Server=RITRAMASRV01;Database=Ritrama2026-PRO;User ID=Npino;Password=unit-test-only;Encrypt=True;TrustServerCertificate=True";

        bool valid = Program.TryValidateProductionConnection(connectionString, out string error);

        valid.Should().BeTrue();
        error.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("Server=RITRAMASRV01;Database=Ritrama2026-PRO;User ID=Npino;Encrypt=True")]
    [InlineData("Server=OTHER;Database=Ritrama2026-PRO;User ID=Npino;Password=unit-test-only")]
    [InlineData("Server=RITRAMASRV01;Database=RITRAMA2025-TEST;User ID=Npino;Password=unit-test-only")]
    public void TryValidateProductionConnection_RejectsMissingCredentialsOrWrongDatabase(
        string connectionString)
    {
        bool valid = Program.TryValidateProductionConnection(connectionString, out string error);

        valid.Should().BeFalse();
        error.Should().NotBeNullOrWhiteSpace();
    }
}
