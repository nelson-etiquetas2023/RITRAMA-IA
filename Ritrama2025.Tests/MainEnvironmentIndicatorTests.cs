using System.Drawing;
using FluentAssertions;
using Xunit;

namespace Ritrama2025.Tests;

[Trait("Categoria", "Unit")]
public class MainEnvironmentIndicatorTests
{
    [Theory]
    [InlineData("Desarrollo", "MODO DESARROLLO", "Ritrama2025 - DESARROLLO")]
    [InlineData("Development", "MODO DESARROLLO", "Ritrama2025 - DESARROLLO")]
    [InlineData("Testing", "MODO PRUEBAS - BASE NO PRODUCTIVA", "Ritrama2025 - TESTING")]
    [InlineData("Production", "MODO PRODUCCION", "Ritrama2025 - PRODUCCION")]
    [InlineData("Produccion", "MODO PRODUCCION", "Ritrama2025 - PRODUCCION")]
    public void CrearPresentacionAmbiente_IdentificaCadaModo(
        string ambiente,
        string textoEsperado,
        string tituloEsperado)
    {
        var presentacion = Main.CrearPresentacionAmbiente(ambiente);

        presentacion.TextoBanner.Should().Be(textoEsperado);
        presentacion.Titulo.Should().Be(tituloEsperado);
        presentacion.Modo.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void CrearPresentacionAmbiente_UsaColoresDistintosParaCadaAmbiente()
    {
        Color desarrollo = Main.CrearPresentacionAmbiente("Desarrollo").Color;
        Color testing = Main.CrearPresentacionAmbiente("Testing").Color;
        Color produccion = Main.CrearPresentacionAmbiente("Produccion").Color;

        desarrollo.Should().NotBe(testing);
        desarrollo.Should().NotBe(produccion);
        testing.Should().NotBe(produccion);
        produccion.Should().Be(Color.FromArgb(110, 190, 40));
    }

    [Fact]
    public void CrearPresentacionAmbiente_NoOcultaUnAmbienteDesconocido()
    {
        var presentacion = Main.CrearPresentacionAmbiente("Staging");

        presentacion.TextoBanner.Should().Contain("Staging");
        presentacion.Titulo.Should().Contain("AMBIENTE NO RECONOCIDO");
    }
}
