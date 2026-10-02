using PlaylistFetcher.Core.Matching;

namespace PlaylistFetcher.Core.Tests.Matching;

public class TextNormalizerTests
{
    [Theory]
    [InlineData("Marée basse", "maree basse")]
    [InlineData("HALOGÈNE", "halogene")]
    [InlineData("Uber Everywhere (feat. Travis Scott)", "uber everywhere")]
    [InlineData("Uber Everywhere ft. Travis Scott", "uber everywhere")]
    [InlineData("MadeinTYO - Uber Everywhere ft. Travis Scott (Official Video)", "madeintyo uber everywhere")]
    [InlineData("Bitter Sweet Symphony (Remastered 2016)", "bitter sweet symphony")]
    [InlineData("Bitter Sweet Symphony - 2016 Remaster", "bitter sweet symphony")]
    [InlineData("Young Girl - Radio Edit", "young girl")]
    [InlineData("Daddy's Groove [Clip officiel]", "daddys groove")]
    [InlineData("Rainbow In The Sky (Official Music Video)", "rainbow in the sky")]
    [InlineData("DJ Paul Elstak - Rainbow In The Sky (Official Audio) [HD]", "dj paul elstak rainbow in the sky")]
    [InlineData("Dark Soldier - Back in the Day Mix", "dark soldier back in the day mix")]
    [InlineData("Riders On The Storm - Fredwreck Remix", "riders on the storm fredwreck remix")]
    [InlineData("UNA DE CANTADITASS??", "una de cantaditass")]
    [InlineData("Don’t Stop The Party", "dont stop the party")]
    [InlineData("", "")]
    public void Normalize(string input, string expected)
    {
        Assert.Equal(expected, TextNormalizer.Normalize(input));
    }

    [Fact]
    public void Tokens_drop_stop_words_but_keep_them_when_nothing_else_remains()
    {
        Assert.Equal(["jacksons"], TextNormalizer.Tokens("The Jacksons"));
        Assert.Equal(["the"], TextNormalizer.Tokens("The"));
    }

    [Theory]
    [InlineData("Beat It (Base Trap Remix)", new[] { "remix" })]
    [InlineData("Low Tide Protocol (Extended Mix)", new[] { "extended" })]
    [InlineData("Song - Live at Wembley", new[] { "live" })]
    [InlineData("Song (Sped Up)", new[] { "sped up" })]
    [InlineData("Song (Nightcore RMX)", new[] { "remix", "nightcore" })]
    [InlineData("Daddy's Groove", new string[0])]
    [InlineData("Olivia (Delivery)", new string[0])]
    public void VersionTags(string input, string[] expected)
    {
        Assert.Equal(expected.Order(), TextNormalizer.VersionTags(input).Order());
    }

    [Theory]
    [InlineData("Paul Elstak - Topic", "Paul Elstak")]
    [InlineData("MadeinTYOVEVO", "MadeinTYO")]
    [InlineData("Snoop Dogg Official", "Snoop Dogg")]
    [InlineData("Cloud 9 Music", "Cloud 9 Music")]
    [InlineData(null, "")]
    public void CleanUploader(string? input, string expected)
    {
        Assert.Equal(expected, TextNormalizer.CleanUploader(input));
    }
}
