using DayFragrancias.Domain.Entities;
using DayFragrancias.Infrastructure.Catalog;

namespace DayFragrancias.Tests;

public class SheetParsingTests
{
    [Test]
    public void CsvTable_ReadsQuotedCellsAndMatchesHeadersIgnoringAccents()
    {
        var table = CsvTable.Parse("\uFEFFID,Nome,Gênero,Notas de topo\r\n1,\"Noite, Intensa\",Masculino,\"Bergamota; \"\"Pimenta\"\"\"\r\n,,,\r\n2,Brisa,Feminino,\n");

        Assert.That(table.Rows, Has.Count.EqualTo(2));
        Assert.That(table.Rows[0].Get("nome"), Is.EqualTo("Noite, Intensa"));
        Assert.That(table.Rows[0].Get("Genero"), Is.EqualTo("Masculino"));
        Assert.That(table.Rows[0].Get("Notas de topo"), Is.EqualTo("Bergamota; \"Pimenta\""));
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

    [TestCase("https://docs.google.com/spreadsheets/d/AbC-123_x/edit?usp=sharing#gid=987", "https://docs.google.com/spreadsheets/d/AbC-123_x/export?format=csv&gid=987")]
    [TestCase("https://docs.google.com/spreadsheets/d/AbC-123_x/edit", "https://docs.google.com/spreadsheets/d/AbC-123_x/export?format=csv")]
    [TestCase("https://docs.google.com/spreadsheets/d/e/2PACX-1v/pubhtml?gid=5&single=true", "https://docs.google.com/spreadsheets/d/e/2PACX-1v/pub?output=csv&gid=5&single=true")]
    [TestCase("https://docs.google.com/spreadsheets/d/e/2PACX-1v/pub?gid=5&single=true&output=csv", "https://docs.google.com/spreadsheets/d/e/2PACX-1v/pub?gid=5&single=true&output=csv")]
    [TestCase("http://localhost:5000/perfumes.csv", "http://localhost:5000/perfumes.csv")]
    public void ToCsvUrl_ConvertsGoogleSheetsLinks(string url, string expected) =>
        Assert.That(SheetValueParser.ToCsvUrl(url), Is.EqualTo(expected));

    [TestCase("https://drive.google.com/file/d/1AbC_d-9/view?usp=drive_link", "1AbC_d-9")]
    [TestCase("https://drive.google.com/open?id=1AbC_d-9", "1AbC_d-9")]
    [TestCase("https://drive.google.com/uc?export=view&id=1AbC_d-9", "1AbC_d-9")]
    public void GetDriveFileId_ReadsCommonDriveLinks(string url, string expected) =>
        Assert.That(SheetValueParser.GetDriveFileId(url), Is.EqualTo(expected));

    [Test]
    public void GetDriveFileId_ReturnsNullForOtherHosts() =>
        Assert.That(SheetValueParser.GetDriveFileId("https://example.com/file/d/123/view"), Is.Null);
}
