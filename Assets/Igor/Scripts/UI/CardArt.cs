using UnityEngine;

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

    public Texture2D SuitSymbol(Card card)
    {
        int index = (int)card.suit;
        if (suits == null || index < 0 || index >= suits.Length)
            return null;
        return suits[index];
    }

    public Texture2D RankSymbol(Card card)
    {
        int index = (int)card.rank - 2;
        if (ranks == null || index < 0 || index >= ranks.Length)
            return null;
        return ranks[index];
    }
}
