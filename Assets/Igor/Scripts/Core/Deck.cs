using System;
using System.Collections.Generic;

public class Deck
{
    private List<Card> cards = new List<Card>();
    private System.Random rng = new System.Random();
    private readonly int deckCount;

    public Deck(int deckCount = 1)
    {
        if (deckCount < 1)
            throw new ArgumentOutOfRangeException(nameof(deckCount), "A shoe must contain at least one deck.");

        this.deckCount = deckCount;
        Refill();
        Shuffle();
    }

    public void Shuffle()
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }

    public Card Draw()
    {
        if (cards.Count == 0)
            throw new InvalidOperationException("The shoe is empty. Start a new round to reshuffle.");

        Card drawn = cards[0];
        cards.RemoveAt(0);
        return drawn;
    }

    public Card Draw(Func<Card, float> weightSelector)
    {
        if (cards.Count == 0)
            throw new InvalidOperationException("The shoe is empty. Start a new round to reshuffle.");
        if (weightSelector == null)
            throw new ArgumentNullException(nameof(weightSelector));

        double totalWeight = 0d;
        var weights = new float[cards.Count];
        for (int i = 0; i < cards.Count; i++)
        {
            float weight = weightSelector(cards[i]);
            if (float.IsNaN(weight) || float.IsInfinity(weight) || weight <= 0f)
                throw new ArgumentOutOfRangeException(nameof(weightSelector), "Card weights must be finite and greater than zero.");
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

        int lastIndex = cards.Count - 1;
        Card lastCard = cards[lastIndex];
        cards.RemoveAt(lastIndex);
        return lastCard;
    }

    private void Refill()
    {
        cards.Clear();
        for (int deck = 0; deck < deckCount; deck++)
            foreach (Suit suit in Enum.GetValues(typeof(Suit)))
                foreach (Rank rank in Enum.GetValues(typeof(Rank)))
                    cards.Add(new Card(suit, rank));
    }
}

public enum LuckBonusType
{
    Test,
    Beer,
    Vodka
}

public static class CasinoLuckBoost
{
    private static readonly Dictionary<LuckBonusType, float> multipliers =
        new Dictionary<LuckBonusType, float>
        {
            { LuckBonusType.Test, 2f },
            { LuckBonusType.Beer, 1.5f },
            { LuckBonusType.Vodka, 2f }
        };

    public static bool IsEnabled { get; private set; }
    public static LuckBonusType ActiveBonus { get; private set; } = LuckBonusType.Test;
    public static float ActiveMultiplier => multipliers[ActiveBonus];

    public static void SetMultiplier(LuckBonusType bonus, float multiplier)
    {
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 1f)
            throw new ArgumentOutOfRangeException(nameof(multiplier), "Luck multipliers must be finite and at least 1.");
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

    public static void Toggle()
    {
        IsEnabled = !IsEnabled;
    }

    public static Card Draw(Deck deck, Func<Card, bool> isFavorable)
    {
        if (deck == null)
            throw new ArgumentNullException(nameof(deck));
        if (isFavorable == null)
            throw new ArgumentNullException(nameof(isFavorable));
        if (!IsEnabled || ActiveMultiplier == 1f)
            return deck.Draw();

        return deck.Draw(card => isFavorable(card) ? ActiveMultiplier : 1f);
    }
}

public static class CasinoGameTiming
{
    public const float ActionPause = 1.2f;
    public const float SelectionDisplay = 0.9f;
    public const float ResultDisplay = 1.4f;
    public const float DiceRollAnimation = 0.65f;
}