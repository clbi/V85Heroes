using V85Heroes.Core.Atg;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Tests;

/// <summary>Riktiga, avskalade svar från ATG sparade 2026-12-10.</summary>
internal static class TestData
{
    public static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", name));

    /// <summary>V85 Jägersro 2026-11-21, avgjord. Vinnare 7-5-12-3-5-8-2-5.</summary>
    public static Game V85Jagersro() => AtgParser.ParseGame(Read("V85_2026-11-21_7_5.json"));

    /// <summary>V75 2026-12-05, avgjord.</summary>
    public static Game V75Results() => AtgParser.ParseGame(Read("V75_2026-12-05_6_5.json"));

    /// <summary>V75 Östersund 2026-12-12, inte startad.</summary>
    public static Game V75Upcoming() => AtgParser.ParseGame(Read("V75_2026-12-12_33_5.json"));
}
