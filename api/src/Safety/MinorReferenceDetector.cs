// ----------------------------------------------------------------------------
//  MinorReferenceDetector - keeps children out of adults-only party stories
//  (child-safety/05).
//
//  WHY IT EXISTS: a party room allows innuendo, and its stories are flirty by design. A
//  harmless word such as "teenager" could then land next to a suggestive one that another
//  player typed, or that the story itself supplies. The filter sees one word at a time and
//  cannot catch that pairing, so a clear reference to a child is blocked on its own.
//
//  TWO RULES:
//    1. Clearly a child ("kid", "schoolgirl", "15 year old"): always blocked.
//    2. Often an adult ("girl", "baby", "student"): blocked only when the same answer also
//       holds a suggestive word, so "girls night" is fine.
//
//  It runs only for party rooms. In every other room a story about kids is the point.
//  Matching reuses SafetyTermList, so disguised spellings are undone the same way.
//
//  Pure: string in, verdict out. No I/O, no state.
// ----------------------------------------------------------------------------

using System.Text.RegularExpressions;

namespace QuibbleStone.Api.Safety;

/// <summary>Detects references to children in text meant for an adults-only party room.</summary>
public static partial class MinorReferenceDetector
{
    private static readonly SafetyTermList ClearlyAChild = SafetyTermList.Parse(
    [
        "child", "children", "childs", "kid", "kids", "kiddo", "kiddos", "kiddie", "kiddies", "toddler", "toddlers",
        "infant", "infants", "newborn", "newborns", "preteen", "preteens", "tween", "tweens", "teen", "teens",
        "teenage", "teenaged", "teenager", "teenagers", "adolescent", "adolescents", "minor", "minors", "underage",
        "underaged", "juvenile", "juveniles", "schoolgirl", "schoolgirls", "schoolboy", "schoolboys", "schoolkid",
        "schoolkids", "schoolchild", "schoolchildren", "kindergarten", "kindergartner", "kindergartners",
        "kindergartener", "kindergarteners", "preschool", "preschooler", "preschoolers", "daycare",
        "jailbait", "loli", "lolis", "lolita", "shota", "grandchild", "grandchildren", "grandkid", "grandkids",
        "stepchild", "stepchildren", "stepkid", "stepkids", "godchild",
        "daughter", "daughters", "granddaughter", "granddaughters", "grandson", "grandsons", "niece", "nieces",
        "nephew", "nephews", "stepdaughter", "stepson",
        "school girl", "school girls", "school boy", "school boys", "little girl", "little girls", "little boy",
        "little boys", "young girl", "young girls", "young boy", "young boys", "baby girl", "baby boy",
        "middle school", "middle schooler", "middle schoolers", "high school", "high schooler", "high schoolers",
        "elementary school", "grade school", "grade schooler", "girl scout", "girl scouts", "boy scout",
        "boy scouts", "barely legal", "under age",
        "+kid rock", "+billy the kid", "+goat kid", "+minor inconvenience", "+minor league",
    ]);

    private static readonly SafetyTermList OftenAnAdult = SafetyTermList.Parse(
    [
        "girl", "girls", "boy", "boys", "baby", "babies", "son", "sons", "student", "students", "pupil", "pupils",
        "school", "schools", "junior", "juniors", "youth", "youths", "youngster", "youngsters", "lad", "lads",
        "lass", "lasses", "classmate", "classmates", "babysitter", "babysitters",
    ]);

    private static readonly SafetyTermList Suggestive = SafetyTermList.Parse(
    [
        "sex", "sexes", "sexy", "sexual", "sexually", "sexier", "sexiest", "nude", "nudes", "nudity", "naked",
        "topless", "bottomless", "horny", "erotic", "erotica", "boob", "boobs", "boobies", "nipple", "nipples",
        "boner", "boners", "dick", "dicks", "schlong", "condom", "condoms", "stripper", "strippers", "strip",
        "stripping", "striptease", "kinky", "lingerie", "thong", "thongs", "seduce", "seduces", "seduced",
        "seducing", "seductive", "spank", "spanks", "spanked", "spanking", "bang", "banging", "shag", "shagging",
        "undress", "undressed", "undressing", "aroused", "arousing", "making out", "make out", "hook up",
        "hooking up", "hooked up", "sleep with", "sleeping with", "slept with", "in bed with", "turned on",
    ]);

    /// <summary>True when the text refers to a child under the rules in the file header.</summary>
    /// <param name="canonical">Output of <see cref="SafetyTextNormalizer.Canonicalize"/>.</param>
    public static bool MentionsMinor(string canonical) =>
        !ContentSafetyFilter.IsClean(canonical, ClearlyAChild)
        || AgeUnderEighteen().Matches(canonical).Any(match => !IsAgedDrinkOrCheese(canonical, match))
        || (!ContentSafetyFilter.IsClean(canonical, OftenAnAdult) && !ContentSafetyFilter.IsClean(canonical, Suggestive));

    // "a 12 year old scotch" is a drink order.
    private static bool IsAgedDrinkOrCheese(string text, Match age) => AgedGoods().IsMatch(text[(age.Index + age.Length)..]);

    // "15 year old", "fifteen-year-old", "15yo", "15 y/o", "aged 15", "age 15". The input
    // is short player text, and every quantifier is bounded or unambiguous.
    [GeneratedRegex(
        @"\b(0?[0-9]|1[0-7]|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen)"
        + @"[ -]*(years?[ -]*olds?|yrs?[ -]*olds?|y/?o)\b"
        + @"|\baged?[ :]+(0?[0-9]|1[0-7]|thirteen|fourteen|fifteen|sixteen|seventeen)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex AgeUnderEighteen();

    [GeneratedRegex(@"^[ ,]*(single malt|scotch|whisky|whiskey|bourbon|rum|tequila|brandy|port|wine|cheddar|cheese)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AgedGoods();
}
