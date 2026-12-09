using System.Collections.Generic;

// Pojedyncza ręka gracza w Blackjacku (gracz może mieć więcej niż jedną po rozdzieleniu par - Split)
public class BlackjackHand
{
    public List<Card> cards = new List<Card>();
    public int bet;
    public bool stand;
    public bool bust;
    public bool doubled;
    public bool fromSplit;
    public bool splitAces;

    // Prawdziwy Blackjack to 21 z pierwszych 2 kart (po Splicie liczy się już jako zwykłe 21)
    public bool IsBlackjack() => cards.Count == 2 && !fromSplit && Calculate() == 21;

    public bool IsOpen => !stand && !bust;
    public int Calculate() => ScoreCards(cards, out _);

    // Miękka ręka = ma asa liczonego jeszcze jako 11 (nie jako 1)
    public bool IsSoft
    {
        get { ScoreCards(cards, out bool soft); return soft; }
    }

    // Liczy sumę punktów; As daje 11, ale jeśli przekraczamy 21 to zbija się go do 1
    public static int ScoreCards(List<Card> list, out bool soft)
    {
        int sum = 0, aces = 0;
        foreach (var c in list)
        {
            if (c.rank == Rank.Ace) { aces++; sum += 11; }
            else if (c.rank >= Rank.Jack) sum += 10;
            else sum += (int)c.rank;
        }
        while (sum > 21 && aces > 0) { sum -= 10; aces--; }
        soft = aces > 0;
        return sum;
    }
}
