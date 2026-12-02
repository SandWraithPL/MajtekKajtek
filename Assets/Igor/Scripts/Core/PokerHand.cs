using System.Collections.Generic;
using System.Linq;

public enum HandRank
{
    HighCard = 0,
    OnePair = 1,
    TwoPair = 2,
    ThreeOfAKind = 3,
    Straight = 4,
    Flush = 5,
    FullHouse = 6,
    FourOfAKind = 7,
    StraightFlush = 8,
    RoyalFlush = 9
}

public class PokerHand
{
    public HandRank rank;
    public List<int> tiebreakers = new List<int>(); // wartości od najwyższej

    // Zwraca wynik gracza: najwyższy możliwy układ z 2 kart własnych + 5 wspólnych
    public static PokerHand Evaluate(List<Card> holeCards, List<Card> community)
    {
        var all = new List<Card>(holeCards);
        all.AddRange(community);

        PokerHand best = null;
        // Sprawdź wszystkie kombinacje 5 z 7 (lub mniej, jeśli wspólnych jeszcze nie ma)
        int n = all.Count;
        for (int a = 0; a < n - 4; a++)
        for (int b = a + 1; b < n - 3; b++)
        for (int c = b + 1; c < n - 2; c++)
        for (int d = c + 1; d < n - 1; d++)
        for (int e = d + 1; e < n; e++)
        {
            var hand = Evaluate5(new List<Card> { all[a], all[b], all[c], all[d], all[e] });
            if (best == null || Compare(hand, best) > 0)
                best = hand;
        }
        return best ?? new PokerHand { rank = HandRank.HighCard, tiebreakers = new List<int> { 0 } };
    }

    private static PokerHand Evaluate5(List<Card> cards)
    {
        var values = cards.Select(c => (int)c.rank).OrderByDescending(v => v).ToList();
        bool flush = cards.Select(c => c.suit).Distinct().Count() == 1;
        bool straight = IsStraight(values, out int straightHigh);

        var groups = cards.GroupBy(c => (int)c.rank)
                          .OrderByDescending(g => g.Count())
                          .ThenByDescending(g => g.Key)
                          .ToList();

        // Royal flush
        if (flush && straight && straightHigh == 14)
            return new PokerHand { rank = HandRank.RoyalFlush, tiebreakers = new List<int> { 14 } };

        // Straight flush
        if (flush && straight)
            return new PokerHand { rank = HandRank.StraightFlush, tiebreakers = new List<int> { straightHigh } };

        // Four of a kind
        if (groups[0].Count() == 4)
        {
            int quad = groups[0].Key;
            int kicker = groups[1].Key;
            return new PokerHand { rank = HandRank.FourOfAKind, tiebreakers = new List<int> { quad, kicker } };
        }

        // Full house
        if (groups[0].Count() == 3 && groups[1].Count() == 2)
            return new PokerHand { rank = HandRank.FullHouse, tiebreakers = new List<int> { groups[0].Key, groups[1].Key } };

        // Flush
        if (flush)
            return new PokerHand { rank = HandRank.Flush, tiebreakers = values };

        // Straight
        if (straight)
            return new PokerHand { rank = HandRank.Straight, tiebreakers = new List<int> { straightHigh } };

        // Three of a kind
        if (groups[0].Count() == 3)
        {
            var kickers = values.Where(v => v != groups[0].Key).Take(2).ToList();
            return new PokerHand { rank = HandRank.ThreeOfAKind, tiebreakers = new List<int> { groups[0].Key }.Concat(kickers).ToList() };
        }

        // Two pair
        if (groups[0].Count() == 2 && groups[1].Count() == 2)
        {
            int highPair = System.Math.Max(groups[0].Key, groups[1].Key);
            int lowPair = System.Math.Min(groups[0].Key, groups[1].Key);
            int kicker = values.First(v => v != highPair && v != lowPair);
            return new PokerHand { rank = HandRank.TwoPair, tiebreakers = new List<int> { highPair, lowPair, kicker } };
        }

        // One pair
        if (groups[0].Count() == 2)
        {
            var kickers = values.Where(v => v != groups[0].Key).Take(3).ToList();
            return new PokerHand { rank = HandRank.OnePair, tiebreakers = new List<int> { groups[0].Key }.Concat(kickers).ToList() };
        }

        // High card
        return new PokerHand { rank = HandRank.HighCard, tiebreakers = values };
    }

    private static bool IsStraight(List<int> values, out int high)
    {
        var distinct = values.Distinct().OrderByDescending(v => v).ToList();
        // A-2-3-4-5 (wheel)
        if (distinct.Contains(14) && distinct.Contains(2) && distinct.Contains(3) && distinct.Contains(4) && distinct.Contains(5))
        {
            high = 5;
            return true;
        }
        for (int i = 0; i <= distinct.Count - 5; i++)
        {
            bool ok = true;
            for (int j = 1; j < 5; j++)
                if (distinct[i + j] != distinct[i] - j) { ok = false; break; }
            if (ok) { high = distinct[i]; return true; }
        }
        high = 0;
        return false;
    }

    public static int Compare(PokerHand a, PokerHand b)
    {
        if (a.rank != b.rank) return a.rank.CompareTo(b.rank);
        for (int i = 0; i < System.Math.Min(a.tiebreakers.Count, b.tiebreakers.Count); i++)
        {
            if (a.tiebreakers[i] != b.tiebreakers[i])
                return a.tiebreakers[i].CompareTo(b.tiebreakers[i]);
        }
        return 0;
    }

    public string Name()
    {
        switch (rank)
        {
            case HandRank.RoyalFlush: return "Poker (Royal Flush)";
            case HandRank.StraightFlush: return "Poker (Straight Flush)";
            case HandRank.FourOfAKind: return "Kareta";
            case HandRank.FullHouse: return "Full House";
            case HandRank.Flush: return "Kolor";
            case HandRank.Straight: return "Strit";
            case HandRank.ThreeOfAKind: return "Trójka";
            case HandRank.TwoPair: return "Dwie pary";
            case HandRank.OnePair: return "Para";
            default: return "Wysoka karta";
        }
    }
        // Ocena dokładnie 5 kart (Five-Card Draw)
    public static PokerHand Evaluate(List<Card> fiveCards)
    {
        if (fiveCards.Count != 5)
            return new PokerHand { rank = HandRank.HighCard, tiebreakers = new List<int> { 0 } };
        return Evaluate5(fiveCards);
    }
}