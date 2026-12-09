using System.Collections.Generic;
using System.Linq;

// Wspólna baza dla gracza i botów w Blackjacku
public abstract class BlackjackPlayer
{
    public string name;
    public List<BlackjackHand> hands = new List<BlackjackHand>();
    public int insuranceBet;
    public bool insuranceDecided;

    public abstract bool WantsToHit(BlackjackGame game, BlackjackHand hand);
    public virtual bool WantsInsurance(BlackjackGame game) => false;
    public virtual bool WantsToDouble(BlackjackGame game, BlackjackHand hand) => false;
    public virtual bool WantsToSplit(BlackjackGame game, BlackjackHand hand) => false;

    public void Reset()
    {
        hands.Clear();
        insuranceBet = 0;
        insuranceDecided = false;
    }

    public bool AllHandsDone() => hands.Count > 0 && hands.All(h => h.stand || h.bust);
}

// Człowiek klika w UI, więc tu decyzje są puste
public class HumanPlayer : BlackjackPlayer
{
    public override bool WantsToHit(BlackjackGame game, BlackjackHand hand) => false;
}

// Bot grający z głową (prosta strategia kasynowa: nie bierze ubezpieczenia, dzieli asy i ósemki)
public class StatisticalPlayer : BlackjackPlayer
{
    public override bool WantsToHit(BlackjackGame game, BlackjackHand hand)
    {
        int total = hand.Calculate();
        if (total >= 21) return false;
        if (hand.IsSoft && total <= 17) return true;
        if (total >= 17) return false;
        if (total <= 11) return true;
        return game.DealerUpcardValue() >= 7; // przy 12-16 dobiera tylko jak krupier ma mocną kartę
    }

    public override bool WantsToDouble(BlackjackGame game, BlackjackHand hand)
    {
        int total = hand.Calculate(), up = game.DealerUpcardValue();
        return total == 11 || (total == 10 && up <= 9) || (total == 9 && up >= 3 && up <= 6);
    }

    public override bool WantsToSplit(BlackjackGame game, BlackjackHand hand)
    {
        Rank r = hand.cards[0].rank;
        if (r == Rank.Ace || r == Rank.Eight) return true;
        if (r == Rank.Five || r >= Rank.Ten) return false;
        return game.DealerUpcardValue() <= 6;
    }
}

// Bot ryzykant: zawsze ubezpiecza, dobiera aż do 19 i dzieli każdą parę
public class RiskyPlayer : BlackjackPlayer
{
    public override bool WantsInsurance(BlackjackGame game) => true;
    public override bool WantsToHit(BlackjackGame game, BlackjackHand hand) => hand.Calculate() < 19;
    public override bool WantsToDouble(BlackjackGame game, BlackjackHand hand) => hand.Calculate() is >= 9 and <= 11;
    public override bool WantsToSplit(BlackjackGame game, BlackjackHand hand) => true;
}
