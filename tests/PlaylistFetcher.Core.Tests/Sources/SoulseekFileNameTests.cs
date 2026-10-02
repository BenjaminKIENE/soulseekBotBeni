using PlaylistFetcher.Core.Sources;

namespace PlaylistFetcher.Core.Tests.Sources;

public class SoulseekFileNameTests
{
    [Theory]
    [InlineData(@"@@abcde\Music\Paul Elstak - May the Forze\08 - Rainbow in the Sky.flac", "Rainbow in the Sky", "Paul Elstak - May the Forze", "flac")]
    [InlineData(@"Music\Hardcore\Paul Elstak - Rainbow In The Sky.mp3", "Paul Elstak - Rainbow In The Sky", "Hardcore", "mp3")]
    [InlineData(@"A\B\01. Torture.FLAC", "Torture", "B", "flac")]
    [InlineData(@"A\B\07_Explosive.mp3", "Explosive", "B", "mp3")]
    [InlineData(@"A\B\A2 - Equal Access.mp3", "Equal Access", "B", "mp3")]
    [InlineData(@"A\B\1-03 Young Girl.m4a", "Young Girl", "B", "m4a")]
    [InlineData(@"A\B\03 Dobermann.flac", "Dobermann", "B", "flac")]
    [InlineData(@"A\B\99 Luftballons.mp3", "99 Luftballons", "B", "mp3")]
    [InlineData(@"A\B\2Pac - Changes.mp3", "2Pac - Changes", "B", "mp3")]
    [InlineData(@"A\B\50 Cent - In Da Club.mp3", "50 Cent - In Da Club", "B", "mp3")]
    [InlineData(@"Victory (1984)\CD1\03 - Torture.flac", "Torture", "Victory (1984)", "flac")]
    [InlineData(@"Victory/Disc 2/03 - Torture.flac", "Torture", "Victory", "flac")]
    [InlineData("Torture.flac", "Torture", null, "flac")]
    [InlineData(@"A\B\cover.jpg", "cover", "B", "jpg")]
    public void Parse(string path, string title, string? folder, string extension)
    {
        var parsed = SoulseekFileName.Parse(path);

        Assert.Equal(title, parsed.Title);
        Assert.Equal(folder, parsed.Folder);
        Assert.Equal(extension, parsed.Extension);
    }

    [Theory]
    [InlineData(@"A\B\x.flac", true)]
    [InlineData(@"A\B\x.MP3", true)]
    [InlineData(@"A\B\x.opus", true)]
    [InlineData(@"A\B\cover.jpg", false)]
    [InlineData(@"A\B\x.cue", false)]
    [InlineData(@"A\B\x.log", false)]
    public void IsAudio(string path, bool expected)
    {
        Assert.Equal(expected, SoulseekFileName.IsAudio(path));
    }
}
