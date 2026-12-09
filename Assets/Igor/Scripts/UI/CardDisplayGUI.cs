using UnityEngine;

public static class CardDisplayGUI
{
    private static int activeDragGroup = -1;
    private static int activeDragStartIndex = -1;
    private static int lastDragIndex = -1;
    private static bool activeDragMoved;
    private static Vector2 dragStartPosition;

    private static GUIStyle rankStyle;
    private static GUIStyle suitStyle;
    private static GUIStyle centerStyle;
    private static GUIStyle backStyle;

    public static bool DrawCard(
        Card card,
        CardArt art,
        bool faceDown,
        bool selectable,
        bool selected,
        out Rect cardRect,
        float width = 54f,
        float imageHeight = 76f)
    {
        return DrawCard(card, art, faceDown, selectable, selected, out cardRect, out _,
            0, -1, width, imageHeight);
    }

    public static bool DrawCard(
        Card card,
        CardArt art,
        bool faceDown,
        bool selectable,
        bool selected,
        out Rect cardRect,
        out bool dragSelected,
        int dragGroup,
        int cardIndex,
        float width = 54f,
        float imageHeight = 76f)
    {
        cardRect = GUILayoutUtility.GetRect(width, imageHeight,
            GUILayout.Width(width), GUILayout.Height(imageHeight));
        return DrawCardAt(card, art, faceDown, selectable, selected, cardRect,
            out dragSelected, dragGroup, cardIndex);
    }

    public static bool DrawCardAt(
        Card card,
        CardArt art,
        bool faceDown,
        bool selectable,
        bool selected,
        Rect cardRect,
        out bool dragSelected,
        int dragGroup = 0,
        int cardIndex = -1,
        Color? tint = null)
    {
        dragSelected = false;
        bool clicked = selectable &&
            ProcessSelectionInput(cardRect, dragGroup, cardIndex, out dragSelected);
        DrawCardFace(cardRect, card, art, faceDown, selected, tint ?? Color.clear);
        return clicked;
    }

    public static void DrawTableBackground(Rect rect)
    {
        Color previousColor = GUI.color;
        GUI.color = new Color(0.08f, 0.32f, 0.19f);
        GUI.Box(rect, GUIContent.none);
        GUI.color = previousColor;
    }

    private static void DrawCardFace(
        Rect rect, Card card, CardArt art, bool faceDown, bool selected, Color tint)
    {
        Color previousColor = GUI.color;
        GUI.color = Color.white;

        Texture2D baseTexture = art != null ? art.blankCard : null;
        if (baseTexture != null)
            GUI.DrawTexture(rect, baseTexture, ScaleMode.StretchToFill, true);
        else
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

        if (faceDown)
        {
            if (art != null && art.back != null)
                GUI.DrawTexture(rect, art.back, ScaleMode.StretchToFill, true);
            else
            {
                GUI.color = new Color(0.10f, 0.23f, 0.38f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = Color.white;
                EnsureStyles();
                backStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(rect.height * 0.28f));
                GUI.Label(rect, "MK", backStyle);
            }
        }

        else
        {
            if (selected)
                DrawSelectionOverlay(rect);
            DrawFaceSymbols(rect, card, art);
        }

        if (tint.a > 0f)
        {
            GUI.color = tint;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        DrawBorder(rect, selected
            ? new Color(0.25f, 0.8f, 0.35f)
            : faceDown ? Color.white : Color.black, selected ? 3f : 1.5f);
        GUI.color = previousColor;
    }

    private static void DrawFaceSymbols(Rect rect, Card card, CardArt art)
    {
        EnsureStyles();

        bool redSuit = card.suit == Suit.Hearts || card.suit == Suit.Diamonds;
        Color symbolColor = redSuit ? new Color(0.72f, 0.08f, 0.12f) : Color.black;
        int cornerFontSize = Mathf.Clamp(Mathf.RoundToInt(rect.width * 0.28f), 11, 16);
        rankStyle.fontSize = cornerFontSize;
        suitStyle.fontSize = cornerFontSize;
        rankStyle.normal.textColor = symbolColor;
        suitStyle.normal.textColor = symbolColor;
        centerStyle.normal.textColor = symbolColor;

        float inset = Mathf.Max(3f, rect.width * 0.08f);
        float cornerWidth = rect.width * 0.32f;
        float cornerHeight = rect.height * 0.25f;
        var rankRect = new Rect(rect.x + inset, rect.y + inset, cornerWidth, cornerHeight);
        var suitRect = new Rect(rect.xMax - cornerWidth - inset, rect.y + inset,
            cornerWidth, cornerHeight);
        var centerRect = new Rect(rect.x + rect.width * 0.12f, rect.y + rect.height * 0.31f,
            rect.width * 0.76f, rect.height * 0.58f);

        Texture2D rankTexture = art != null ? art.RankSymbol(card) : null;
        Texture2D suitTexture = art != null ? art.SuitSymbol(card) : null;
        string rankText = card.rank == Rank.Ace ? "A" : card.RankSymbol();
        if (rankTexture == null && suitTexture == null)
        {
            var cornerRect = new Rect(rect.x + inset, rect.y + inset,
                rect.width * 0.72f, cornerHeight);
            GUI.Label(cornerRect, $"{card.SuitSymbol()} {rankText}", rankStyle);
        }
        else
        {
            if (rankTexture != null)
                GUI.DrawTexture(rankRect, rankTexture, ScaleMode.ScaleToFit, true);
            else
                GUI.Label(rankRect, rankText, rankStyle);

            if (suitTexture != null)
                GUI.DrawTexture(suitRect, suitTexture, ScaleMode.ScaleToFit, true);
            else
                GUI.Label(suitRect, card.SuitSymbol(), suitStyle);
        }

        if (suitTexture != null)
            GUI.DrawTexture(centerRect, suitTexture, ScaleMode.ScaleToFit, true);
        else
        {
            centerStyle.fontSize = Mathf.Max(18, Mathf.RoundToInt(rect.height * 0.40f));
            GUI.Label(centerRect, card.SuitSymbol(), centerStyle);
        }
    }

    private static void EnsureStyles()
    {
        if (rankStyle != null) return;

        rankStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        suitStyle = new GUIStyle(rankStyle)
        {
            alignment = TextAnchor.UpperRight
        };
        centerStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 30,
            fontStyle = FontStyle.Bold
        };
        backStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };
        backStyle.normal.textColor = Color.white;
    }

    private static void ProcessSelectionInput(
        Rect cardRect,
        int dragGroup,
        int cardIndex,
        out bool clicked,
        out bool dragSelected)
    {
        clicked = false;
        dragSelected = false;
        Event current = Event.current;
        int controlId = GUIUtility.GetControlID(FocusType.Passive, cardRect);

        if (current.type == EventType.MouseDown && current.button == 0 &&
            cardRect.Contains(current.mousePosition))
        {
            GUIUtility.hotControl = controlId;
            activeDragGroup = dragGroup;
            activeDragStartIndex = cardIndex;
            lastDragIndex = cardIndex;
            activeDragMoved = false;
            dragStartPosition = current.mousePosition;
            current.Use();
            return;
        }

        if (current.type == EventType.MouseDrag && GUIUtility.hotControl != 0 &&
            activeDragGroup == dragGroup)
        {
            if (!activeDragMoved &&
                (current.mousePosition - dragStartPosition).sqrMagnitude >= 64f)
                activeDragMoved = true;

            if (activeDragMoved)
            {
                if (cardIndex == activeDragStartIndex)
                    dragSelected = true;
                if (cardRect.Contains(current.mousePosition) && lastDragIndex != cardIndex)
                {
                    dragSelected = true;
                    lastDragIndex = cardIndex;
                }
            }
            return;
        }

        if (current.type == EventType.MouseUp && GUIUtility.hotControl == controlId)
        {
            clicked = !activeDragMoved && cardRect.Contains(current.mousePosition);
            GUIUtility.hotControl = 0;
            activeDragGroup = -1;
            activeDragStartIndex = -1;
            lastDragIndex = -1;
            activeDragMoved = false;
            current.Use();
        }
    }

    private static bool ProcessSelectionInput(
        Rect cardRect,
        int dragGroup,
        int cardIndex,
        out bool dragSelected)
    {
        ProcessSelectionInput(cardRect, dragGroup, cardIndex, out bool clicked, out dragSelected);
        return clicked;
    }

    private static void DrawSelectionOverlay(Rect cardRect)
    {
        Color previousColor = GUI.color;
        GUI.color = new Color(0.55f, 1f, 0.55f, 0.18f);
        GUI.DrawTexture(cardRect, Texture2D.whiteTexture);
        GUI.color = previousColor;
    }

    private static void DrawBorder(Rect rect, Color color, float thickness)
    {
        Color previousColor = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.color = previousColor;
    }
}

public static class CasinoLuckBoostGUI
{
    public static void DrawToggle(GUIStyle buttonStyle)
    {
        string state = CasinoLuckBoost.IsEnabled ? "ON" : "OFF";
        string label = $"Luck x{CasinoLuckBoost.ActiveMultiplier:0.##}: {state}";
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button(label, buttonStyle, GUILayout.Width(156f), GUILayout.Height(28f)))
            CasinoLuckBoost.Toggle();
        GUILayout.EndHorizontal();
    }
}
