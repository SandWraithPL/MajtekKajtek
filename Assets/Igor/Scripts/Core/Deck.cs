using System;
using System.Collections.Generic;

// Talia (lub kilka talii naraz np. 6 w Blackjacku). Karty są fizycznie usuwane przy dobieraniu,
// więc nigdy nie pojawi się duplikat ponad normalną liczbę kart w talii.
public class Deck
{
    private readonly List<Card> cards = new List<Card>();
    private readonly System.Random rng = new System.Random();
    private readonly int deckCount;

    public Deck(int deckCount = 1)
    {
        if (deckCount < 1)
            throw new ArgumentOutOfRangeException(nameof(deckCount), "Musi być przynajmniej jedna talia.");

        this.deckCount = deckCount;
        Refill();
        Shuffle();
    }

    // Zwykłe tasowanie Fisher-Yates
    public void Shuffle()
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }

    // Dobiera pierwszą kartę z góry (czysty los bez żadnych wspomagaczy)
    public Card Draw()
    {
        if (cards.Count == 0)
            throw new InvalidOperationException("Talia jest pusta - zacznij nową rundę.");

        Card drawn = cards[0];
        cards.RemoveAt(0);
        return drawn;
    }

    // Dobiera kartę z wagami (np. przy włączonym Luck Boost) - wybiera tylko z kart, które realnie zostały w talii
    public Card Draw(Func<Card, float> weightSelector)
    {
        if (cards.Count == 0)
            throw new InvalidOperationException("Talia jest pusta - zacznij nową rundę.");
        if (weightSelector == null)
            throw new ArgumentNullException(nameof(weightSelector));

        double totalWeight = 0d;
        var weights = new float[cards.Count];
        for (int i = 0; i < cards.Count; i++)
        {
            float weight = weightSelector(cards[i]);
            if (float.IsNaN(weight) || float.IsInfinity(weight) || weight <= 0f)
                throw new ArgumentOutOfRangeException(nameof(weightSelector), "Wagi kart muszą być > 0.");
            weights[i] = weight;
            totalWeight += weight;
        }

        double target = rng.NextDouble() * totalWeight;
        for (int i = 0; i < cards.Count; i++)
        {
            target -= weights[i];
            if (target < 0d)
            {
                Card drawn = cards[i];
                cards.RemoveAt(i);
                return drawn;
            }
        }

        int last = cards.Count - 1;
        Card lastCard = cards[last];
        cards.RemoveAt(last);
        return lastCard;
    }

    private void Refill()
    {
        cards.Clear();
        for (int d = 0; d < deckCount; d++)
            foreach (Suit suit in Enum.GetValues(typeof(Suit)))
                foreach (Rank rank in Enum.GetValues(typeof(Rank)))
                    cards.Add(new Card(suit, rank));
    }
}

// Typy bonusów do szczęścia (docelowo np. po wypiciu piwa/wódki na statku)
public enum LuckBonusType { Test, Beer, Vodka }

// Tymczasowy/testowy system farta: jak jest OFF to szanse są w 100% normalne,
// a jak ON to gracz ma większą szansę na dobre karty/kości, a boty i krupier mniejszą.
public static class CasinoLuckBoost
{
    private static readonly Dictionary<LuckBonusType, float> multipliers = new Dictionary<LuckBonusType, float>
    {
        { LuckBonusType.Test, 50f },
        { LuckBonusType.Beer, 50f },
        { LuckBonusType.Vodka, 50f }
    };

    public static bool IsEnabled { get; private set; }
    public static LuckBonusType ActiveBonus { get; private set; } = LuckBonusType.Test;
    public static float ActiveMultiplier => multipliers[ActiveBonus];

    public static void SetMultiplier(LuckBonusType bonus, float multiplier)
    {
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 1f)
            throw new ArgumentOutOfRangeException(nameof(multiplier), "Mnożnik musi być >= 1.");
        if (!multipliers.ContainsKey(bonus))
            throw new ArgumentOutOfRangeException(nameof(bonus));

        multipliers[bonus] = multiplier;
    }

    public static void ActivateBonus(LuckBonusType bonus)
    {
        if (!multipliers.ContainsKey(bonus))
            throw new ArgumentOutOfRangeException(nameof(bonus));
        ActiveBonus = bonus;
    }

    public static void Toggle() => IsEnabled = !IsEnabled;
    public static void SetEnabled(bool enabled) => IsEnabled = enabled;

    // Dobiera korzystną kartę częściej (dla gracza)
    public static Card Draw(Deck deck, Func<Card, bool> isFavorable) =>
        DrawWeighted(deck, isFavorable, ActiveMultiplier);

    // Dobiera korzystną kartę rzadziej (dla przeciwników AI i krupiera)
    public static Card DrawUnfavorable(Deck deck, Func<Card, bool> isFavorable) =>
        DrawWeighted(deck, isFavorable, 1f / ActiveMultiplier);

    private static Card DrawWeighted(Deck deck, Func<Card, bool> isFavorable, float favorableWeight)
    {
        if (deck == null) throw new ArgumentNullException(nameof(deck));
        if (isFavorable == null) throw new ArgumentNullException(nameof(isFavorable));
        if (!IsEnabled || ActiveMultiplier == 1f)
            return deck.Draw();

        return deck.Draw(card => isFavorable(card) ? favorableWeight : 1f);
    }

    // Ważony rzut kością do Tysiąca (przy wyłączonym Luck zwykłe 1..6)
    public static int RollDie(Random rng, Func<int, bool> isFavorable, bool boostPlayer)
    {
        if (rng == null) throw new ArgumentNullException(nameof(rng));
        if (!IsEnabled || ActiveMultiplier == 1f || isFavorable == null)
            return rng.Next(1, 7);

        double totalWeight = 0d;
        var weights = new float[6];
        float favorableWeight = boostPlayer ? ActiveMultiplier : (1f / ActiveMultiplier);
        for (int face = 1; face <= 6; face++)
        {
            float w = isFavorable(face) ? favorableWeight : 1f;
            weights[face - 1] = w;
            totalWeight += w;
        }

        double target = rng.NextDouble() * totalWeight;
        for (int face = 1; face <= 6; face++)
        {
            target -= weights[face - 1];
            if (target < 0d) return face;
        }
        return 6;
    }
}

// Wspólne czasy przerw i animacji w sekundach (żeby wszędzie tempo było równe 0.5s)
public static class CasinoGameTiming
{
    public const float ActionPause = 0.5f;
    public const float SelectionDisplay = 0.5f;
    public const float ResultDisplay = 1.4f;
    public const float DiceRollAnimation = 0.65f;
}
