using System.Text.RegularExpressions;
using V85Heroes.Core.Export;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Tests;

public class HtmlReportTests
{
    private static string Generate(out Participant anna)
    {
        var game = TestData.V85Jagersro();
        anna = new Participant { Name = "Anna <script>", Color = "#F59E0B" };
        var coupon = new Coupon
        {
            ParticipantId = anna.Id, GameId = game.Id, RowPrice = 0.5m,
            Legs = new[] { 7, 5, 12, 3, 5, 8, 2, 4 }.Select(n => new List<int> { n }).ToList(),
        };
        return HtmlReport.Generate("Gänget & co", new[] { game }, new[] { coupon }, new[] { anna },
            new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(1)));
    }

    [Fact]
    public void Is_self_contained_with_data_and_static_fallback()
    {
        var html = Generate(out _);
        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.DoesNotContain("__DATA__", html);
        Assert.DoesNotContain("__STATIC__", html);
        Assert.Contains("Gänget &amp; co", html);
        Assert.Contains("10 december 2026", html);
        Assert.Contains("\"win\":1063", html);
        Assert.Contains("Topplista, all tid", html);
        // Inga externa resurser.
        Assert.DoesNotMatch(new Regex("(src|href)=\"https?://"), html);
    }

    [Fact]
    public void Contains_picks_per_leg_for_drill_down()
    {
        var html = Generate(out _);
        // Avdelning 8: spik på 4, vinnaren var 5.
        Assert.Contains("{\"n\":8,\"h\":[4],\"hit\":false", html);
        Assert.Contains("\"minPay\":5", html);
        Assert.Contains("\"win\":[{\"name\":", html);
        Assert.Contains("id=\"detailcard\"", html);

        var (games, coupons) = StatsServiceTests.Data();
        var full = HtmlReport.Generate("Exempel", games, coupons, new[] { StatsServiceTests.Anna, StatsServiceTests.Bosse }, DateTimeOffset.Now);
        var dir = Environment.GetEnvironmentVariable("V85_REPORT_OUT");
        if (!string.IsNullOrEmpty(dir)) File.WriteAllText(Path.Combine(dir, "report.html"), full);
    }

    [Fact]
    public void Names_cannot_break_out_of_script_or_markup()
    {
        var html = Generate(out _);
        Assert.DoesNotContain("Anna <script>", html);
        Assert.Contains("Anna &lt;script&gt;", html);
        Assert.Contains("Anna \\u003cscript\\u003e", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void File_name_is_safe()
    {
        Assert.Equal("Gänget-co-statistik-2026-12-10.html", HtmlReport.FileName("Gänget & co", new DateTime(2026, 12, 10)));
    }
}

public class CsvExportTests
{
    [Fact]
    public void Writes_one_line_per_finished_game_and_participant()
    {
        var game = TestData.V85Jagersro();
        var p = new Participant { Name = "Anna; \"A\"" };
        var c = new Coupon
        {
            ParticipantId = p.Id, GameId = game.Id, RowPrice = 0.5m,
            Legs = new[] { 7, 5, 12, 3, 5, 8, 2, 4 }.Select(n => new List<int> { n }).ToList(),
        };
        var lines = V85Heroes.Core.Export.CsvExport.Results(new[] { game }, new[] { c }, new[] { p })
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Equal("2026-11-21;V85;Jägersro;\"Anna; \"\"A\"\"\";1;0,50;1063,00;1062,50;7;8", lines[1]);
    }
}
