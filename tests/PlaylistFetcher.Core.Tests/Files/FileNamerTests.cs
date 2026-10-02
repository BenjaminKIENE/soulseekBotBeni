using PlaylistFetcher.Core.Files;

namespace PlaylistFetcher.Core.Tests.Files;

public class FileNamerTests
{
    [Fact]
    public void Default_pattern_joins_artists()
    {
        var name = FileNamer.Build("{artiste} - {titre}", ["Marlon Hoffstadt", "DJ Daddy Trance"], "Daddy's Groove", "Album", 1);

        Assert.Equal("Marlon Hoffstadt, DJ Daddy Trance - Daddy's Groove", name);
    }

    [Fact]
    public void All_fields_and_unknown_placeholders()
    {
        var name = FileNamer.Build("{numero} {ALBUM} - {titre} {inconnu}", ["A"], "T", "Victory", 3);

        Assert.Equal("03 Victory - T {inconnu}", name);
    }

    [Theory]
    [InlineData("AC/DC: Back In Black?", "AC-DC- Back In Black_")]
    [InlineData("UNA DE CANTADITASS??", "UNA DE CANTADITASS__")]
    [InlineData("Say \"Hi\" <now> *", "Say 'Hi' _now_ _")]
    [InlineData("Trailing dots...", "Trailing dots")]
    [InlineData("  spaces   inside  ", "spaces inside")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("???", "___")]
    [InlineData("...", "Sans titre")]
    public void Sanitize_produces_valid_windows_names(string input, string expected)
    {
        Assert.Equal(expected, FileNamer.Sanitize(input));
    }

    [Fact]
    public void Sanitize_truncates_long_names()
    {
        Assert.Equal(150, FileNamer.Sanitize(new string('a', 300)).Length);
    }
}
