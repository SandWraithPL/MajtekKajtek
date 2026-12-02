using System.Collections.Generic;

public abstract class PokerPlayer
{
    public string name;
    public int chips;
    public List<Card> hand = new List<Card>();
    public int currentBet;
    public int totalBetThisHand;
    public bool folded;
    public bool allIn;
    public bool isDealer;
    public bool isSmallBlind;
    public bool isBigBlind;

    public bool hasDiscarded;
    public List<int> cardsToDiscard = new List<int>();

    public abstract int DecideAction(PokerGame game, int toCall);
    public abstract List<int> DecideDiscard(PokerGame game);

    public void ResetForHand()
    {
        hand.Clear();
        currentBet = 0;
        totalBetThisHand = 0;
        folded = false;
        allIn = false;
        isDealer = false;
        isSmallBlind = false;
        isBigBlind = false;
        hasDiscarded = false;
        cardsToDiscard.Clear();
    }

    public void ResetForStreet() { currentBet = 0; }
    public bool IsActive => !folded && !allIn;

    // Realna ocena sily reki w skali 0..1 (nie rank/9)
    protected float HandStrength()
    {
        var eval = PokerHand.Evaluate(hand);
        switch (eval.rank)
        {
            case HandRank.RoyalFlush: return 1.0f;
            case HandRank.StraightFlush: return 0.97f;
            case HandRank.FourOfAKind: return 0.93f;
            case HandRank.FullHouse: return 0.88f;
            case HandRank.Flush: return 0.80f;
            case HandRank.Straight: return 0.72f;
            case HandRank.ThreeOfAKind: return 0.62f;
            case HandRank.TwoPair: return 0.50f;
            case HandRank.OnePair:
                // Para asow jest mocniejsza niz para dwojek
                int pairValue = eval.tiebreakers[0];
                return 0.30f + (pairValue / 14f) * 0.15f; // 0.30..0.45
            default:
                // HighCard - im wyzsza karta, tym lepiej
                int high = eval.tiebreakers[0];
                return 0.05f + (high / 14f) * 0.20f; // 0.05..0.25
        }
    }
}

public class HumanPokerPlayer : PokerPlayer
{
    public override int DecideAction(PokerGame game, int toCall) => 0;
    public override List<int> DecideDiscard(PokerGame game) => new List<int>();
}

// ─── AI OSTROZNY (statystyczny) ──────────────────────────────────────────────
public class CarefulPokerAI : PokerPlayer
{
    public float aggression = 0.7f;
    public float bluffChance = 0.08f;

    public override int DecideAction(PokerGame game, int toCall)
    {
        float strength = HandStrength();

        // Blef rzadko
        if (toCall == 0 && UnityEngine.Random.value < bluffChance)
            return game.bigBlind * 2;

        if (toCall == 0)
        {
            // Check albo bet, jesli reka jest sensowna
            if (strength > 0.45f && UnityEngine.Random.value < 0.7f)
                return game.bigBlind * 2;
            return 0;
        }

        float potOdds = (float)toCall / (game.pot + toCall);

        // Z mocna reka - raise
        if (strength > 0.65f && game.currentBet < chips / 3)
            return toCall + game.bigBlind * 2;

        // Z sensowna reka - call, jesli pot odds sa oplacalne
        if (strength * aggression >= potOdds)
            return toCall;

        // Ze slaba reka - fold, ale nie zawsze (czasem sprawdzi tanio)
        if (toCall <= game.bigBlind && UnityEngine.Random.value < 0.3f)
            return toCall;

        return -1;
    }

    public override List<int> DecideDiscard(PokerGame game)
    {
        // Statystycznie: zachowaj pary/trojki/itd., wymien reszte.
        // Bez pary - zachowaj DWIE najwyzsze karty (np. A,K)
        var keep = new HashSet<int>();
        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < hand.Count; i++)
        {
            int v = (int)hand[i].rank;
            if (!groups.ContainsKey(v)) groups[v] = new List<int>();
            groups[v].Add(i);
        }

        foreach (var g in groups.Values)
            if (g.Count >= 2)
                foreach (var idx in g) keep.Add(idx);

        if (keep.Count == 0)
        {
            var sorted = new List<int>();
            for (int i = 0; i < hand.Count; i++) sorted.Add(i);
            sorted.Sort((a, b) => ((int)hand[b].rank).CompareTo((int)hand[a].rank));
            keep.Add(sorted[0]);
            keep.Add(sorted[1]);
        }

        var discard = new List<int>();
        for (int i = 0; i < hand.Count; i++)
            if (!keep.Contains(i)) discard.Add(i);

        if (discard.Count > 4) discard.RemoveRange(4, discard.Count - 4);
        return discard;
    }
}

// ─── AI RYZYKOWNY ────────────────────────────────────────────────────────────
public class RiskyPokerAI : PokerPlayer
{
    public float aggression = 1.3f;
    public float bluffChance = 0.30f;

    public override int DecideAction(PokerGame game, int toCall)
    {
        float strength = HandStrength();

        // Blef czesto
        if (toCall == 0 && UnityEngine.Random.value < bluffChance)
            return game.bigBlind * 3;

        if (toCall == 0)
        {
            if (UnityEngine.Random.value < 0.5f)
                return game.bigBlind * 2;
            return 0;
        }

        float potOdds = (float)toCall / (game.pot + toCall);

        // Czesciej podbija, nawet z srednia reka
        if (strength > 0.45f && game.currentBet < chips / 2)
            return toCall + game.bigBlind * 3;

        // Czasem sprawdza z slaba reka (blef/curiosity)
        if (strength * aggression >= potOdds || UnityEngine.Random.value < 0.25f)
            return toCall;

        return -1;
    }

    public override List<int> DecideDiscard(PokerGame game)
    {
        // Ryzykant: wymienia wiecej, zachowuje tylko pary i jedna najwyzsza karte
        var keep = new HashSet<int>();
        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < hand.Count; i++)
        {
            int v = (int)hand[i].rank;
            if (!groups.ContainsKey(v)) groups[v] = new List<int>();
            groups[v].Add(i);
        }

        foreach (var g in groups.Values)
            if (g.Count >= 2)
                foreach (var idx in g) keep.Add(idx);

        if (keep.Count == 0)
        {
            int best = 0;
            for (int i = 1; i < hand.Count; i++)
                if ((int)hand[i].rank > (int)hand[best].rank) best = i;
            keep.Add(best);
        }

        var discard = new List<int>();
        for (int i = 0; i < hand.Count; i++)
            if (!keep.Contains(i)) discard.Add(i);

        if (discard.Count > 4) discard.RemoveRange(4, discard.Count - 4);
        return discard;
    }
}