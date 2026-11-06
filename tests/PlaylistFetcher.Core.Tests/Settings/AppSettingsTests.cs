using PlaylistFetcher.Core.Model;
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

    [Theory]
    [InlineData("{artiste}")]
    [InlineData("{numero} - {album}")]
    public void Naming_pattern_without_title_is_rejected(string pattern)
    {
        Assert.Contains(nameof(AppSettings.NamingPattern), new AppSettings { NamingPattern = pattern }.Validate().Keys);
    }

    [Theory]
    [InlineData("FLAC,WAV")]
    [InlineData("FLAC,FLAC")]
    public void Unknown_or_duplicate_quality_labels_are_rejected(string order)
    {
        Assert.Contains(nameof(AppSettings.QualityOrder), new AppSettings { QualityOrder = order.Split(',') }.Validate().Keys);
    }

    [Fact]
    public void Destination_folder_must_be_absolute()
    {
        Assert.Contains(nameof(AppSettings.DestinationFolder), new AppSettings { DestinationFolder = @"Musique\Playlists" }.Validate().Keys);
        Assert.Empty(new AppSettings { DestinationFolder = @"D:\Musique" }.Validate());
    }

    [Theory]
    [InlineData(80)]
    [InlineData(70000)]
    public void Soulseek_listen_port_outside_1024_65535_is_rejected(int port)
    {
        Assert.Contains(nameof(AppSettings.SoulseekListenPort), new AppSettings { SoulseekListenPort = port }.Validate().Keys);
    }

    [Fact]
    public void Soulseek_listen_port_defaults_to_50300()
    {
        Assert.Equal(50300, new AppSettings().SoulseekListenPort);
    }

    [Fact]
    public void Negative_or_all_zero_weights_are_rejected()
    {
        var zero = new AppSettings { MatchWeights = new() { Text = 0, Duration = 0, Quality = 0 } };
        var negative = new AppSettings { MatchWeights = new() { Text = -1 } };

        Assert.Contains(nameof(AppSettings.MatchWeights), zero.Validate().Keys);
        Assert.Contains(nameof(AppSettings.MatchWeights), negative.Validate().Keys);
    }

    [Fact]
    public void Match_options_follow_the_quality_order()
    {
        var options = new AppSettings { QualityOrder = ["MP3 320", "FLAC", "autres"], DurationToleranceSeconds = 5 }.ToMatchOptions();

        Assert.Equal([AudioQuality.Mp3_320, AudioQuality.Flac, AudioQuality.Other], options.QualityOrder);
        Assert.Equal(TimeSpan.FromSeconds(5), options.DurationTolerance);
    }

    [Fact]
    public void Blank_naming_pattern_and_empty_quality_order_are_rejected()
    {
        var errors = new AppSettings { NamingPattern = "  ", QualityOrder = [] }.Validate();

        Assert.Contains(nameof(AppSettings.NamingPattern), errors.Keys);
        Assert.Contains(nameof(AppSettings.QualityOrder), errors.Keys);
    }
}
