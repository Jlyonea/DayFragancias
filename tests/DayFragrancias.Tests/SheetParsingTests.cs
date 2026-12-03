using DayFragrancias.Domain.Entities;
using DayFragrancias.Infrastructure.Catalog;

namespace DayFragrancias.Tests;

public class SheetParsingTests
{
    [Test]
    public void CsvTable_SkipsBlankRowsAndMatchesHeadersIgnoringAccents()
    {
        var table = CsvTable.FromRecords(
        [
            ["ID", "Nome", "Gênero", "Notas de topo"],
            ["1", "Noite, Intensa", "Masculino", "Bergamota; Pimenta"],
            ["", " ", "", ""],
            ["2", "Brisa", "Feminino"]
        ]);

        Assert.That(table.Rows, Has.Count.EqualTo(2));
        Assert.That(table.Rows[0].Get("nome"), Is.EqualTo("Noite, Intensa"));
        Assert.That(table.Rows[0].Get("Genero"), Is.EqualTo("Masculino"));
        Assert.That(table.Rows[0].Get("Notas de topo"), Is.EqualTo("Bergamota; Pimenta"));
        Assert.That(table.Rows[1].SheetRow, Is.EqualTo(4));
        Assert.That(table.Rows[1].Get("Coluna inexistente"), Is.Empty);
    }

    [TestCase("R$ 1.299,90", 1299.90)]
    [TestCase("289,90", 289.90)]
    [TestCase("289.90", 289.90)]
    [TestCase("1,299.90", 1299.90)]
    [TestCase("1.500", 1500)]
    [TestCase("45", 45)]
    public void TryParseDecimal_AcceptsBrazilianAndInvariantFormats(string text, decimal expected)
    {
        Assert.That(SheetValueParser.TryParseDecimal(text, out var value), Is.True);
        Assert.That(value, Is.EqualTo(expected));
    }

    [Test]
    public void TryParseDecimal_RejectsTextWithoutDigits() =>
        Assert.That(SheetValueParser.TryParseDecimal("sob consulta", out _), Is.False);

    [TestCase("Masculino", PerfumeGender.Male)]
    [TestCase(" feminino ", PerfumeGender.Female)]
    [TestCase("F", PerfumeGender.Female)]
    public void ParseGender_RecognizesPortugueseValues(string text, PerfumeGender expected) =>
        Assert.That(SheetValueParser.ParseGender(text), Is.EqualTo(expected));

    [Test]
    public void ParseGender_ReturnsNullForUnknownValues() =>
        Assert.That(SheetValueParser.ParseGender("Unissex"), Is.Null);

    [TestCase("", true, true)]
    [TestCase("Sim", false, true)]
    [TestCase("NÃO", true, false)]
    [TestCase("x", false, true)]
    public void ParseYesNo_UsesDefaultForBlankCells(string text, bool defaultValue, bool expected) =>
        Assert.That(SheetValueParser.ParseYesNo(text, defaultValue), Is.EqualTo(expected));

    [Test]
    public void ParseList_SplitsOnCommaAndSemicolonAndRemovesDuplicates() =>
        Assert.That(SheetValueParser.ParseList("Bergamota, Limão; bergamota ,, Pimenta"), Is.EqualTo(new[] { "Bergamota", "Limão", "Pimenta" }));

    [TestCase("Sauvage Dior.JPG", "sauvage-dior.jpg")]
    [TestCase("C:\\Fotos\\Perfume  Feménino (2).png", "perfume-femenino-2.png")]
    [TestCase("../../segredo.webp", "segredo.webp")]
    [TestCase("   ", "")]
    public void PhotoLibrary_NormalizeName_ProducesSafeComparableNames(string text, string expected) =>
        Assert.That(CatalogPhotoLibrary.NormalizeName(text), Is.EqualTo(expected));
}
