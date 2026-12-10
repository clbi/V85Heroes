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
