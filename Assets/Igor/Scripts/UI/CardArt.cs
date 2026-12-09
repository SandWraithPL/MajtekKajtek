using UnityEngine;

// Kontener na grafiki kart (wrzuca się w Inspectorze Unity jako ScriptableObject).
// Działa na 2 sposoby: albo 52 gotowe obrazki PNG w fullCards, albo osobne tło + symbole + rangi.
[CreateAssetMenu(fileName = "CardArt", menuName = "Majtek Kajtek/Card Art")]
public class CardArt : ScriptableObject
{
    [Header("Szablon karty i rewers")]
    public Texture2D blankCard;
    public Texture2D back;

    [Header("Przezroczyste symbole PNG")]
    [Tooltip("Cztery przezroczyste symbole w kolejności: pik, kier, karo, trefl.")]
    public Texture2D[] suits = new Texture2D[4];
    [Tooltip("Trzynaście przezroczystych rang w kolejności: 2-A.")]
    public Texture2D[] ranks = new Texture2D[13];

    [Header("Gotowe pełne karty PNG (opcjonalnie 52 szt: Pik 2-A, Kier 2-A, Karo 2-A, Trefl 2-A)")]
    public Texture2D[] fullCards = new Texture2D[52];

    public Texture2D FullCard(Card card)
    {
        if (card == null || fullCards == null || fullCards.Length < 52) return null;
        int i = (int)card.suit * 13 + ((int)card.rank - 2);
        return i >= 0 && i < fullCards.Length ? fullCards[i] : null;
    }

    public Texture2D SuitSymbol(Card card) =>
        suits != null && (int)card.suit >= 0 && (int)card.suit < suits.Length ? suits[(int)card.suit] : null;

    public Texture2D RankSymbol(Card card)
    {
        int i = (int)card.rank - 2;
        return ranks != null && i >= 0 && i < ranks.Length ? ranks[i] : null;
    }
}
