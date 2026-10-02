using PlaylistFetcher.Core.Matching;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Settings;

namespace PlaylistFetcher.Core.Tests.Matching;

/// <summary>Cas réels : titres de la playlist de test et résultats YouTube observés (yt-dlp, octobre 2026).</summary>
public class MatcherTests
{
    private const double Threshold = 0.80;
    private static readonly MatchOptions Options = new AppSettings().ToMatchOptions();
    private readonly Matcher _matcher = new();

    private static Track Ref(string title, string[] artists, int seconds) =>
        new(title, artists, "Album", TimeSpan.FromSeconds(seconds), null, null);

    private static Candidate YouTube(string title, string uploader, int? seconds) =>
        new("YouTube", "id", title, uploader, seconds is null ? null : TimeSpan.FromSeconds(seconds.Value), AudioQuality.Other, "YouTube");

    private double Score(Track track, Candidate candidate) => _matcher.Score(track, candidate, Options).Score;

    // Paul Elstak - Rainbow in the Sky, 3:27 sur Spotify ; 5 premiers résultats de « ytsearch5 ».
    private static readonly Track Rainbow = Ref("Rainbow in the Sky", ["Paul Elstak"], 207);

    [Fact]
    public void Official_topic_upload_with_matching_duration_passes_the_threshold()
    {
        var score = Score(Rainbow, YouTube("Rainbow in the Sky", "Paul Elstak - Topic", 208));

        Assert.True(score >= Threshold, $"score {score}");
    }

    [Fact]
    public void Same_song_with_a_30s_longer_clip_falls_below_the_threshold()
    {
        var score = Score(Rainbow, YouTube("Dj Paul Elstak - Rainbow In The Sky", "Cloud 9 Music", 237));

        Assert.True(score < Threshold, $"score {score}");
    }

    [Fact]
    public void Extended_version_is_ranked_far_below_the_original()
    {
        var topic = Score(Rainbow, YouTube("Rainbow in the Sky", "Paul Elstak - Topic", 208));
        var extended = Score(Rainbow, YouTube("DJ Paul Elstak - Rainbow In The Sky (K&A's Extended Blast) 1995", "Pete Neeson", 328));

        Assert.True(extended < 0.5, $"extended {extended}");
        Assert.True(topic - extended > 0.4);
    }

    [Fact]
    public void Best_candidate_of_the_real_search_is_the_topic_upload()
    {
        Candidate[] results =
        [
            YouTube("Dj Paul Elstak - Rainbow In The Sky", "Cloud 9 Music", 237),
            YouTube("Rainbow in the Sky", "Paul Elstak - Topic", 208),
            YouTube("DJ Paul Elstak - Rainbow In The Sky (Official Music Video)", "Cloud 9 Music", 242),
            YouTube("DJ Paul Elstak - Rainbow In The Sky (K&A's Extended Blast) 1995", "Pete Neeson", 328),
            YouTube("Dj Paul Elstak - Rainbow In The Sky", "Back Catalogue", 219),
        ];

        var best = results.Select(c => _matcher.Score(Rainbow, c, Options)).MaxBy(r => r.Score)!;

        Assert.Equal("Paul Elstak - Topic", best.Candidate.Context);
    }

    [Fact]
    public void Featuring_in_brackets_and_platform_noise_are_ignored()
    {
        var track = Ref("Uber Everywhere (feat. Travis Scott)", ["MadeinTYO", "Travis Scott"], 181);

        var score = Score(track, YouTube("MadeinTYO - Uber Everywhere ft. Travis Scott (Official Video)", "MadeinTYOVEVO", 183));

        Assert.True(score >= Threshold, $"score {score}");
    }

    [Fact]
    public void Accents_and_case_do_not_matter()
    {
        var track = Ref("Marée basse", ["Lune Verte"], 222);

        var score = Score(track, YouTube("LUNE VERTE - MAREE BASSE", "Lune Verte", 222));

        Assert.True(score >= Threshold, $"score {score}");
    }

    [Fact]
    public void Original_is_penalised_when_the_reference_is_a_remix()
    {
        var track = Ref("Beat It (Base Trap Remix)", ["StarBoy"], 172);

        var original = _matcher.Score(track, YouTube("Michael Jackson - Beat It (Official Video)", "Michael Jackson", 172), Options);

        Assert.True(original.Score < 0.6, $"score {original.Score}");
        Assert.Contains(original.Notes, n => n.Contains("remix"));
    }

    [Fact]
    public void Matching_remix_passes()
    {
        var track = Ref("Beat It (Base Trap Remix)", ["StarBoy"], 172);

        var score = Score(track, YouTube("StarBoy - Beat It (Base Trap Remix)", "StarBoy", 171));

        Assert.True(score >= Threshold, $"score {score}");
    }

    [Fact]
    public void Long_mix_matches_on_its_duration_and_a_short_track_does_not()
    {
        var track = Ref("UNA DE CANTADITASS??", ["MarioMK"], 3457);

        var mix = Score(track, YouTube("MarioMK - UNA DE CANTADITASS??", "MarioMK", 3459));
        var shortOne = Score(track, YouTube("MarioMK - UNA DE CANTADITASS", "MarioMK", 190));

        Assert.True(mix >= Threshold, $"mix {mix}");
        Assert.True(shortOne < Threshold, $"short {shortOne}");
    }

    [Fact]
    public void Unrelated_song_scores_low()
    {
        var score = Score(Rainbow, YouTube("Crazy Frog - Axel F (Official Video)", "Crazy Frog", 207));

        Assert.True(score < 0.5, $"score {score}");
    }

    [Fact]
    public void Duration_note_reports_the_signed_gap()
    {
        var result = _matcher.Score(Rainbow, YouTube("Rainbow in the Sky", "Paul Elstak - Topic", 292), Options);

        Assert.Contains("Durée : +85 s", result.Notes);
    }

    [Fact]
    public void Within_tolerance_has_no_duration_note()
    {
        var result = _matcher.Score(Rainbow, YouTube("Rainbow in the Sky", "Paul Elstak - Topic", 210), Options);

        Assert.DoesNotContain(result.Notes, n => n.StartsWith("Durée"));
    }

    [Fact]
    public void Quality_order_ranks_flac_above_lossy()
    {
        var flac = new Candidate("Soulseek", "f", "Paul Elstak - Rainbow in the Sky.flac", null, TimeSpan.FromSeconds(207), AudioQuality.Flac, "FLAC");
        var mp3 = flac with { Quality = AudioQuality.Mp3_320, QualityLabel = "MP3 320" };
        var other = flac with { Quality = AudioQuality.Other, QualityLabel = "MP3 192" };

        var scores = new[] { flac, mp3, other }.Select(c => Score(Rainbow, c)).ToList();

        Assert.True(scores[0] > scores[1] && scores[1] > scores[2], string.Join(" ", scores));
    }

    [Fact]
    public void Weights_are_configurable()
    {
        var durationOnly = Options with { Weights = new MatchWeights { Text = 0, Duration = 1, Quality = 0 } };

        var result = _matcher.Score(Rainbow, YouTube("Crazy Frog - Axel F", "Crazy Frog", 207), durationOnly);

        Assert.Equal(1, result.Score);
    }

    private static Candidate Soulseek(PeerInfo peer, AudioQuality quality = AudioQuality.Flac) =>
        new("Soulseek", @"Music\Paul Elstak - May the Forze\08 - Rainbow in the Sky.flac", "Rainbow in the Sky",
            "Paul Elstak - May the Forze", TimeSpan.FromSeconds(207), quality, "FLAC", peer, 30_000_000);

    private static readonly Track RainbowWithAlbum = new("Rainbow in the Sky", ["Paul Elstak"], "May the Forze", TimeSpan.FromSeconds(207), null, null);

    [Fact]
    public void Soulseek_flac_with_artist_album_folder_and_free_fast_peer_scores_near_one()
    {
        var result = _matcher.Score(RainbowWithAlbum, Soulseek(new PeerInfo("p", true, 0, 2_000_000)), Options);

        Assert.True(result.Score >= 0.95, $"score {result.Score}");
        Assert.Empty(result.Notes);
    }

    [Fact]
    public void Busy_slow_peer_is_ranked_below_a_free_fast_one_and_explained()
    {
        var free = _matcher.Score(RainbowWithAlbum, Soulseek(new PeerInfo("a", true, 0, 2_000_000)), Options);
        var busy = _matcher.Score(RainbowWithAlbum, Soulseek(new PeerInfo("b", false, 14, 30_000)), Options);

        Assert.True(free.Score - busy.Score >= 0.08, $"{free.Score} vs {busy.Score}");
        Assert.Contains("Pas de slot libre", busy.Notes);
        Assert.Contains("14 en file chez le pair", busy.Notes);
        Assert.Contains("Débit faible", busy.Notes);
    }

    [Fact]
    public void Peer_weight_does_not_apply_to_youtube()
    {
        var withPeerWeight = Options with { Weights = new MatchWeights { Peer = 10 } };
        var candidate = YouTube("Rainbow in the Sky", "Paul Elstak - Topic", 208);

        Assert.Equal(_matcher.Score(Rainbow, candidate, Options).Score, _matcher.Score(Rainbow, candidate, withPeerWeight).Score);
    }

    [Fact]
    public void Album_words_in_the_folder_do_not_lower_the_score()
    {
        var noAlbum = _matcher.Score(Rainbow, Soulseek(new PeerInfo("p", true, 0, 2_000_000)), Options);
        var withAlbum = _matcher.Score(RainbowWithAlbum, Soulseek(new PeerInfo("p", true, 0, 2_000_000)), Options);

        Assert.True(withAlbum.Score > noAlbum.Score);
    }

    [Fact]
    public void Unknown_duration_is_neutral_and_noted()
    {
        var result = _matcher.Score(Rainbow, YouTube("Rainbow in the Sky", "Paul Elstak - Topic", null), Options);

        Assert.Contains("Durée inconnue", result.Notes);
        Assert.InRange(result.Score, 0.6, 0.9);
    }
}
