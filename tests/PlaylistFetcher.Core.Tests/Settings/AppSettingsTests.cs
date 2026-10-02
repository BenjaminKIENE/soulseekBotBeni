using PlaylistFetcher.Core.Settings;

namespace PlaylistFetcher.Core.Tests.Settings;

public class AppSettingsTests
{
    [Fact]
    public void Defaults_match_the_mockups_and_are_valid()
    {
        var settings = new AppSettings();

        Assert.Equal("{artiste} - {titre}", settings.NamingPattern);
        Assert.Equal(4, settings.MaxConcurrentDownloads);
        Assert.Equal(["FLAC", "MP3 320", "autres"], settings.QualityOrder);
        Assert.Equal(0.80, settings.MatchThreshold);
        Assert.Equal(3, settings.DurationToleranceSeconds);
        Assert.True(settings.YoutubeFallback);
        Assert.Empty(settings.Validate());
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void Threshold_outside_0_1_is_rejected(double threshold)
    {
        var errors = new AppSettings { MatchThreshold = threshold }.Validate();

        Assert.Contains(nameof(AppSettings.MatchThreshold), errors.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void Concurrent_downloads_outside_1_16_is_rejected(int value)
    {
        var errors = new AppSettings { MaxConcurrentDownloads = value }.Validate();

        Assert.Contains(nameof(AppSettings.MaxConcurrentDownloads), errors.Keys);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(61)]
    public void Duration_tolerance_outside_0_60_is_rejected(int value)
    {
        var errors = new AppSettings { DurationToleranceSeconds = value }.Validate();

        Assert.Contains(nameof(AppSettings.DurationToleranceSeconds), errors.Keys);
    }

    [Fact]
    public void Blank_naming_pattern_and_empty_quality_order_are_rejected()
    {
        var errors = new AppSettings { NamingPattern = "  ", QualityOrder = [] }.Validate();

        Assert.Contains(nameof(AppSettings.NamingPattern), errors.Keys);
        Assert.Contains(nameof(AppSettings.QualityOrder), errors.Keys);
    }
}
