using PlaylistFetcher.Core.Sources;

namespace PlaylistFetcher.Core.Tests.Sources;

public class SpotifyLinkTests
{
    [Theory]
    [InlineData("https://open.spotify.com/playlist/6yC5ZAOoHLcLcoAJjhukj8")]
    [InlineData("https://open.spotify.com/playlist/6yC5ZAOoHLcLcoAJjhukj8?si=abc123def456")]
    [InlineData("https://open.spotify.com/intl-fr/playlist/6yC5ZAOoHLcLcoAJjhukj8?si=x")]
    [InlineData("https://open.spotify.com/intl-pt-br/playlist/6yC5ZAOoHLcLcoAJjhukj8")]
    [InlineData("http://open.spotify.com/playlist/6yC5ZAOoHLcLcoAJjhukj8/")]
    [InlineData("spotify:playlist:6yC5ZAOoHLcLcoAJjhukj8")]
    [InlineData("6yC5ZAOoHLcLcoAJjhukj8")]
    [InlineData("  https://open.spotify.com/playlist/6yC5ZAOoHLcLcoAJjhukj8  ")]
    public void Accepts_known_formats(string link)
    {
        Assert.True(SpotifyLink.TryParsePlaylistId(link, out var id));
        Assert.Equal("6yC5ZAOoHLcLcoAJjhukj8", id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://open.spotify.com/album/6yC5ZAOoHLcLcoAJjhukj8")]
    [InlineData("https://open.spotify.com/track/6yC5ZAOoHLcLcoAJjhukj8")]
    [InlineData("https://evil.example/playlist/6yC5ZAOoHLcLcoAJjhukj8")]
    [InlineData("https://open.spotify.com/playlist/tooShort")]
    [InlineData("Artiste - Titre")]
    public void Rejects_other_inputs(string? link)
    {
        Assert.False(SpotifyLink.TryParsePlaylistId(link, out _));
    }
}
