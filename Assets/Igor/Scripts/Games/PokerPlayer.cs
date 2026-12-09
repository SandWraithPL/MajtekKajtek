using System;
using System.Collections.Generic;
using System.Linq;

public enum PokerActionKind { None, SmallBlind, BigBlind, Check, Call, Bet, Raise, Fold, AllIn, Draw }

// Wspólna klasa dla gracza i botów w Pokerze (5-Card Draw)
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
    public bool raisedThisStreet;
    public PokerActionKind lastAction = PokerActionKind.None;
    public int lastActionAmount;

    public bool hasDiscarded;
    public List<int> cardsToDiscard = new List<int>();

    private static readonly Random rng = new Random();

    public abstract int DecideAction(PokerGame game, int toCall);
    public abstract List<int> DecideDiscard(PokerGame game);

    public void ResetForHand()
    {
        hand.Clear();
        currentBet = totalBetThisHand = 0;
        folded = allIn = isDealer = isSmallBlind = isBigBlind = raisedThisStreet = hasDiscarded = false;
        lastAction = PokerActionKind.None;
        lastActionAmount = 0;
        cardsToDiscard.Clear();
    }

    public void ResetForStreet()
    {
        currentBet = 0;
        raisedThisStreet = false;
        if (!folded && !allIn)
        {
            lastAction = PokerActionKind.None;
            lastActionAmount = 0;
        }
    }

    public bool IsActive => !folded && !allIn;
    protected static float Random01() => (float)rng.NextDouble();

    // Ocena siły ręki w skali 0..1 (boty na jej podstawie decydują czy pasować, czy podbijać)
    protected float HandStrength()
    {
        var eval = PokerHand.Evaluate(hand);
        return eval.rank switch
        {
            HandRank.RoyalFlush => 1.0f,
            HandRank.StraightFlush => 0.97f,
            HandRank.FourOfAKind => 0.93f,
            HandRank.FullHouse => 0.88f,
            HandRank.Flush => 0.80f,
            HandRank.Straight => 0.72f,
            HandRank.ThreeOfAKind => 0.62f,
            HandRank.TwoPair => 0.50f,
            HandRank.OnePair => 0.30f + (eval.tiebreakers[0] / 14f) * 0.15f,
            _ => 0.05f + (eval.tiebreakers[0] / 14f) * 0.20f
        };
    }

    // Wspólny pomocnik do wymiany kart: zachowuje wszystkie pary/trójki/karety, a jak ich nie ma to N najwyższych kart
    protected List<int> KeepPairsAndHighCards(int highCardsWhenNoPair)
    {
        var keep = new HashSet<int>();
        foreach (var group in hand.Select((c, i) => (c, i)).GroupBy(x => (int)x.c.rank))
            if (group.Count() >= 2)
                foreach (var item in group) keep.Add(item.i);

        if (keep.Count == 0)
        {
            foreach (int idx in Enumerable.Range(0, hand.Count)
                .OrderByDescending(i => (int)hand[i].rank)
                .Take(highCardsWhenNoPair))
                keep.Add(idx);
        }

        return Enumerable.Range(0, hand.Count).Where(i => !keep.Contains(i)).Take(4).ToList();
    }
}

public class HumanPokerPlayer : PokerPlayer
{
    public override int DecideAction(PokerGame game, int toCall) => 0;
    public override List<int> DecideDiscard(PokerGame game) => new List<int>();
}

// Bot ostrożny: gra zachowawczo, rzadko blefuje i zostawia 2 najwyższe karty gdy nie ma pary
public class CarefulPokerAI : PokerPlayer
{
    public float aggression = 0.7f;
    public float bluffChance = 0.08f;

    public override int DecideAction(PokerGame game, int toCall)
    {
        float strength = HandStrength();

        if (toCall == 0)
        {
            if (game.CanRaise && (Random01() < bluffChance || (strength > 0.45f && Random01() < 0.55f)))
                return Math.Max(game.MinimumRaiseTo, game.currentBet + game.bigBlind * 2);
            return 0;
        }

        float potOdds = (float)toCall / (game.pot + toCall);
        bool canReRaise = game.raisesThisStreet == 0 || (game.raisesThisStreet < 2 && strength >= 0.78f);
        if (!raisedThisStreet && game.CanRaise && canReRaise && strength > 0.65f
            && game.currentBet < chips / 3 && toCall <= game.bigBlind * 4)
            return Math.Max(game.MinimumRaiseTo, game.currentBet + game.bigBlind * 2);

        if (strength * aggression >= potOdds || (toCall <= game.bigBlind && Random01() < 0.3f))
            return toCall;

        return -1;
    }

    public override List<int> DecideDiscard(PokerGame game) => KeepPairsAndHighCards(2);
}

// Bot ryzykant: częściej podbija i blefuje, ale z limitem na rundę żeby nie było nieskończonej pętli podbić
public class RiskyPokerAI : PokerPlayer
{
    public float aggression = 1.25f;
    public float bluffChance = 0.18f;

    public override int DecideAction(PokerGame game, int toCall)
    {
        float strength = HandStrength();

        if (toCall == 0)
        {
            if (game.CanRaise)
            {
                if (Random01() < bluffChance)
                    return Math.Max(game.MinimumRaiseTo, game.currentBet + game.bigBlind * 3);
                if (strength > 0.40f && Random01() < 0.55f)
                    return Math.Max(game.MinimumRaiseTo, game.currentBet + game.bigBlind * 2);
            }
            return 0;
        }

        float potOdds = (float)toCall / (game.pot + toCall);
        bool shouldRaise = (game.raisesThisStreet == 0 && strength > 0.48f)
            || (game.raisesThisStreet == 1 && strength >= 0.65f)
            || strength >= 0.85f;
        if (!raisedThisStreet && game.CanRaise && shouldRaise && game.currentBet < chips / 3)
            return Math.Max(game.MinimumRaiseTo, game.currentBet + game.bigBlind * 2);

        if (strength * aggression >= potOdds || (toCall <= game.bigBlind * 2 && Random01() < 0.25f))
            return toCall;

        return -1;
    }

    public override List<int> DecideDiscard(PokerGame game) => KeepPairsAndHighCards(1);
}
