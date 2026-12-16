using System;
using System.Linq;

internal static class V2Checks
{
    public static void Run()
    {
        Require(AliasSearch.For(new Entry { Id = 114, Item = true, Chinese = "妈妈的刀" }, "md"), "Alias initials find Mom's Knife");
        Require(!BridgeFields.Parse("token=a token=b").Any(), "Ambiguous named fields rejected");
        Require(SpindownAdvisor.Preview(9, id => id == 7 || id == 4 || id == 3).SequenceEqual(new[] { 7, 4, 3 }), "Spindown skips unavailable entries");
        Require(SacrificeRewards.Next(5).Contains("33%") && SacrificeRewards.Next(12).Contains("50%"), "Sacrifice probabilities and overflow");
        Require(ChallengeInfo.All.Count == 45 && ChallengeInfo.All.Select(x => x.Id).Distinct().Count() == 45, "Complete challenge roster");
    }
    static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }
}
