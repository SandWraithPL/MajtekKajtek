// Podstawowe typy karty: kolor i wartość (od 2 do Asa)
public enum Suit { Spades, Hearts, Diamonds, Clubs }
public enum Rank { Two = 2, Three, Four, Five, Six, Seven, Eight, Nine, Ten, Jack, Queen, King, Ace }

public class Card
{
    public Suit suit;
    public Rank rank;

    public Card(Suit s, Rank r) { suit = s; rank = r; }

    public string SuitSymbol() => suit switch
    {
        Suit.Spades => "♠",
        Suit.Hearts => "♥",
        Suit.Diamonds => "♦",
        Suit.Clubs => "♣",
        _ => "?"
    };

    public string RankSymbol() => rank switch
    {
        Rank.Ten => "10",
        Rank.Jack => "J",
        Rank.Queen => "Q",
        Rank.King => "K",
        Rank.Ace => "A",
        >= Rank.Two and <= Rank.Nine => ((int)rank).ToString(),
        _ => "?"
    };

    public override string ToString() => SuitSymbol() + RankSymbol();
}
