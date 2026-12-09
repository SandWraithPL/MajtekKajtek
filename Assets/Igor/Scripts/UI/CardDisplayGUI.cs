using System.Collections.Generic;
using UnityEngine;

// Rysowanie kart w OnGUI: lot z talii krupiera, obrót (flip), płynne przyciemnienie, podniesienie po najechaniu/wyborze
public static class CardDisplayGUI
{
    private sealed class CardVisualState
    {
        public float startedAt, lastSeenAt, lastRepaintAt, liftOffset;
        public float flipStartedAt = -10f;
        public bool initializedFace, lastFaceDown, prevFaceDown, hasTint, hasOriginRect;
        public Color currentTint = Color.clear;
        public Rect originRect;
    }

    private const float CardRevealDuration = 0.22f;
    private const float CardFlightDuration = 0.36f;
    private const float CardFlipDuration = 0.26f;
    public const float CardReturnDuration = 0.5f;
    public const float ShuffleDuration = 1.5f;

    private static readonly Dictionary<Card, CardVisualState> cardStates = new Dictionary<Card, CardVisualState>();

    // Ostatni prostokąt na stole w którym rysowaliśmy każdą kartę - animacje lotu startują właśnie z niego
    private static readonly Dictionary<Card, Rect> lastCardRects = new Dictionary<Card, Rect>();

    // Karty które właśnie lecą do talii albo na kupkę muck (loty zawsze naraz, z własnych pozycji)
    private sealed class ReturnState { public Rect fromRect, toRect; public float startedAt; }
    private static readonly Dictionary<Card, ReturnState> returningCards = new Dictionary<Card, ReturnState>();

    private static int activeDragGroup = -1, activeDragStartIndex = -1, lastDragIndex = -1;
    private static bool activeDragMoved;
    private static Vector2 dragStartPosition;

    private static GUIStyle rankStyle, suitStyle, centerStyle, backStyle;

    public static bool DrawCard(Card card, CardArt art, bool faceDown, bool selectable, bool selected,
        out Rect cardRect, float width = 54f, float imageHeight = 76f) =>
        DrawCard(card, art, faceDown, selectable, selected, out cardRect, out _, 0, -1, width, imageHeight);

    public static bool DrawCard(Card card, CardArt art, bool faceDown, bool selectable, bool selected,
        out Rect cardRect, out bool dragSelected, int dragGroup, int cardIndex, float width = 54f, float imageHeight = 76f)
    {
        cardRect = GUILayoutUtility.GetRect(width, imageHeight, GUILayout.Width(width), GUILayout.Height(imageHeight));
        return DrawCardAt(card, art, faceDown, selectable, selected, cardRect, out dragSelected, dragGroup, cardIndex);
    }

    public static bool DrawCardAt(Card card, CardArt art, bool faceDown, bool selectable, bool selected,
        Rect cardRect, out bool dragSelected, int dragGroup = 0, int cardIndex = -1,
        Color? tint = null, Rect? dealFromRect = null)
    {
        dragSelected = false;
        bool clicked = selectable && ProcessSelectionInput(cardRect, dragGroup, cardIndex, out dragSelected);

        // W Unity OnGUI leci kilka razy na klatkę; animacje liczymy tylko przy rysowaniu (Repaint), kiedy Rect jest prawdziwy
        if (Event.current.type != EventType.Repaint || cardRect.width <= 1f)
            return clicked;

        CardVisualState state = GetVisualState(card, faceDown, dealFromRect);
        float now = Time.unscaledTime;
        lastCardRects[card] = cardRect;
        float dt = Mathf.Clamp(now - state.lastRepaintAt, 0f, 0.1f);
        state.lastRepaintAt = now;

        Color targetTint = tint ?? Color.clear;
        if (!state.hasTint) { state.currentTint = targetTint; state.hasTint = true; }
        else state.currentTint = Color.Lerp(state.currentTint, targetTint, Mathf.Clamp01(dt * 12f));

        bool hovered = selectable && cardRect.Contains(Event.current.mousePosition);
        float targetLift = selected ? -7f : hovered ? -3f : 0f;
        state.liftOffset = Mathf.Lerp(state.liftOffset, targetLift, Mathf.Clamp01(dt * 14f));

        Rect animRect = cardRect;
        float flipScaleX = 1f;
        bool showFaceDown = faceDown;

        if (state.hasOriginRect)
        {
            // Lot łukiem z talii do gracza i obrót na awers pod koniec lotu
            float raw = Mathf.Clamp01((now - state.startedAt) / CardFlightDuration);
            float t = Mathf.SmoothStep(0f, 1f, raw);
            float w = Mathf.Lerp(state.originRect.width, cardRect.width, t);
            float h = Mathf.Lerp(state.originRect.height, cardRect.height, t);
            float cx = Mathf.Lerp(state.originRect.center.x, cardRect.center.x, t);
            float cy = Mathf.Lerp(state.originRect.center.y, cardRect.center.y, t) - Mathf.Sin(raw * Mathf.PI) * 18f;
            animRect = new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h);

            if (raw < 1f && !faceDown)
            {
                if (raw < 0.55f) showFaceDown = true;
                else
                {
                    float fp = (raw - 0.55f) / 0.45f;
                    flipScaleX = Mathf.Max(0.06f, Mathf.Abs(Mathf.Cos(fp * Mathf.PI)));
                    showFaceDown = fp < 0.5f;
                }
            }
            else ApplyFlip(state, now, faceDown, ref flipScaleX, ref showFaceDown);
        }
        else
        {
            float scale = Mathf.Lerp(0.80f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - state.startedAt) / CardRevealDuration)));
            animRect = new Rect(cardRect.center.x - cardRect.width * scale * 0.5f,
                cardRect.center.y - cardRect.height * scale * 0.5f, cardRect.width * scale, cardRect.height * scale);
            ApplyFlip(state, now, faceDown, ref flipScaleX, ref showFaceDown);
        }

        float finalW = animRect.width * flipScaleX;
        Rect displayRect = new Rect(animRect.center.x - finalW * 0.5f, animRect.y + state.liftOffset, finalW, animRect.height);
        DrawCardFace(displayRect, card, art, showFaceDown, selected, selectable, hovered, state.currentTint);
        return clicked;
    }

    private static void ApplyFlip(CardVisualState state, float now, bool faceDown, ref float scaleX, ref bool showFaceDown)
    {
        float p = Mathf.Clamp01((now - state.flipStartedAt) / CardFlipDuration);
        if (p < 1f)
        {
            scaleX = Mathf.Max(0.06f, Mathf.Abs(Mathf.Cos(p * Mathf.PI)));
            showFaceDown = p < 0.5f ? state.prevFaceDown : faceDown;
        }
    }

    private static CardVisualState GetVisualState(Card card, bool faceDown, Rect? dealFromRect)
    {
        float now = Time.unscaledTime;
        if (!cardStates.TryGetValue(card, out CardVisualState state))
        {
            state = new CardVisualState
            {
                startedAt = now, lastSeenAt = now, lastRepaintAt = now,
                initializedFace = true, lastFaceDown = faceDown, prevFaceDown = faceDown,
                hasOriginRect = dealFromRect.HasValue && dealFromRect.Value.width > 1f,
                originRect = dealFromRect ?? default
            };
            cardStates.Add(card, state);
        }
        else
        {
            state.lastSeenAt = now;
            if (!state.initializedFace) { state.initializedFace = true; state.lastFaceDown = state.prevFaceDown = faceDown; }
            else if (state.lastFaceDown != faceDown) { state.prevFaceDown = state.lastFaceDown; state.lastFaceDown = faceDown; state.flipStartedAt = now; }
        }

        // Czyścimy stare karty których dawno nie rysowano żeby słownik nie puchł w nieskończoność
        if (cardStates.Count > 512)
        {
            var stale = new List<Card>();
            foreach (var entry in cardStates) if (now - entry.Value.lastSeenAt > 2f) stale.Add(entry.Key);
            foreach (var c in stale) { cardStates.Remove(c); lastCardRects.Remove(c); }
        }
        return state;
    }

    // Ustawia pozycję z której karta ma odlecieć - np. dla kart na kupce muck, które nie mają własnego miejsca
    public static void SetCardHomeRect(Card card, Rect rect)
    {
        if (card != null) lastCardRects[card] = rect;
    }

    // Rejestruje lot kart do wskazanego miejsca (powrót do talii albo odrzucenie na kupkę muck).
    // Wszystkie lecą naraz, a każda startuje z miejsca na stole gdzie ostatnio leżała.
    public static void RegisterCardFlight(System.Collections.Generic.IEnumerable<Card> cards, Rect toRect, Rect fallbackFromRect)
    {
        float now = Time.unscaledTime;
        foreach (var card in cards)
        {
            if (card == null) continue;
            Rect from = lastCardRects.TryGetValue(card, out Rect r) && r.width > 1f ? r : fallbackFromRect;
            returningCards[card] = new ReturnState { fromRect = from, toRect = toRect, startedAt = now };
        }
    }

    // Zwraca true dopóki trwa animacja powrotu kart - Tester czeka zanim ruszy tasowanie
    public static bool AreCardsReturning()
    {
        if (returningCards.Count == 0) return false;
        float now = Time.unscaledTime;
        foreach (var rs in returningCards.Values)
            if (now - rs.startedAt < CardReturnDuration) return true;
        returningCards.Clear();
        return false;
    }

    // Rysuje wszystkie karty w locie (wywołaj raz na klatkę w OnGUI, po stole a przed talią i kupką muck)
    public static void DrawReturningCards(CardArt art)
    {
        if (returningCards.Count == 0 || Event.current.type != EventType.Repaint) return;
        float now = Time.unscaledTime;
        var done = new System.Collections.Generic.List<Card>();
        foreach (var kv in returningCards)
        {
            float t = Mathf.Clamp01((now - kv.Value.startedAt) / CardReturnDuration);
            if (t >= 1f) { done.Add(kv.Key); continue; }
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            // Lot łukiem do talii - na początku pełny rozmiar, pod koniec kurczy się do rozmiaru talii
            float w = Mathf.Lerp(kv.Value.fromRect.width, kv.Value.toRect.width, smooth);
            float h = Mathf.Lerp(kv.Value.fromRect.height, kv.Value.toRect.height, smooth);
            float cx = Mathf.Lerp(kv.Value.fromRect.center.x, kv.Value.toRect.center.x, smooth);
            float cy = Mathf.Lerp(kv.Value.fromRect.center.y, kv.Value.toRect.center.y, smooth)
                       - Mathf.Sin(t * Mathf.PI) * 14f;
            float alpha = t > 0.75f ? 1f - (t - 0.75f) / 0.25f : 1f;
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Rect r = new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h);
            DrawBackBody(r, art);
            DrawBorder(r, new Color(0.75f, 0.70f, 0.60f, 0.65f * alpha), 1.2f);
            GUI.color = prev;
        }
        foreach (var c in done) returningCards.Remove(c);
    }

    // Rysuje stos odwróconych kart (talię na stole); jak interactive=true to można w nią kliknąć
    public static bool DrawDeckStack(Rect rect, CardArt art, int layers = 3, bool interactive = false, Color? customHighlightColor = null)
    {
        if (rect.width <= 1f) return false;
        bool clicked = interactive && GUI.enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        if (Event.current.type != EventType.Repaint) return clicked;

        bool hovered = interactive && GUI.enabled && rect.Contains(Event.current.mousePosition);
        int count = Mathf.Clamp(layers, 1, 4);
        for (int i = count - 1; i >= 0; i--)
        {
            float off = i * 2.2f;
            float lift = (i == 0 && hovered) ? -3f : 0f;
            Rect layerRect = new Rect(rect.x + off, rect.y + off + lift, rect.width, rect.height);
            DrawDeckCardBack(layerRect, art, interactive && GUI.enabled, hovered && i == 0, customHighlightColor);
        }
        return clicked;
    }

    private static void DrawDeckCardBack(Rect rect, CardArt art, bool highlighted, bool hovered, Color? customHighlight)
    {
        Color prev = GUI.color;
        DrawBackBody(rect, art);

        if (highlighted)
        {
            Color glow = customHighlight ?? new Color(0.88f, 0.74f, 0.36f);
            float pulse = 0.5f + 0.5f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f));
            GUI.color = new Color(glow.r, glow.g, glow.b, hovered ? 0.22f : 0.12f * pulse);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            DrawBorder(rect, hovered ? Color.Lerp(glow, Color.white, 0.25f) : Color.Lerp(Color.Lerp(Color.black, glow, 0.78f), glow, pulse), 1.8f);
        }
        else DrawBorder(rect, new Color(0.75f, 0.78f, 0.82f, 0.55f), 1.2f);

        GUI.color = prev;
    }

    // Dębowo-sukienne tło stołu w stylu kajuty pirackiej
    public static void DrawTableBackground(Rect rect)
    {
        Color prev = GUI.color;
        GUI.color = new Color(0.14f, 0.09f, 0.06f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color(0.30f, 0.21f, 0.12f);
        GUI.DrawTexture(Inset(rect, 3f), Texture2D.whiteTexture);
        GUI.color = new Color(0.07f, 0.21f, 0.15f);
        Rect felt = Inset(rect, 5f);
        GUI.DrawTexture(felt, Texture2D.whiteTexture);
        GUI.color = new Color(0.09f, 0.25f, 0.18f, 0.55f);
        GUI.DrawTexture(new Rect(felt.x + felt.width * 0.06f, felt.y + felt.height * 0.08f, felt.width * 0.88f, felt.height * 0.84f), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    private static Rect Inset(Rect r, float p) =>
        new Rect(r.x + p, r.y + p, Mathf.Max(0f, r.width - p * 2f), Mathf.Max(0f, r.height - p * 2f));

    private static void DrawBackBody(Rect rect, CardArt art)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.26f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 3f, rect.width, rect.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (art != null && art.back != null)
        {
            GUI.DrawTexture(rect, art.back, ScaleMode.StretchToFill, true);
            return;
        }
        GUI.color = new Color(0.10f, 0.23f, 0.38f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color(0.18f, 0.34f, 0.52f);
        GUI.DrawTexture(Inset(rect, 3f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        EnsureStyles();
        backStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(rect.height * 0.24f));
        GUI.Label(rect, "MK", backStyle);
    }

    private static void DrawCardFace(Rect rect, Card card, CardArt art, bool faceDown, bool selected, bool selectable, bool hovered, Color tint)
    {
        Color prev = GUI.color;
        if (faceDown) DrawBackBody(rect, art);
        else
        {
            GUI.color = new Color(0f, 0f, 0f, 0.28f);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 3f, rect.width, rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            Texture2D fullCard = art != null ? art.FullCard(card) : null;
            if (fullCard != null) GUI.DrawTexture(rect, fullCard, ScaleMode.StretchToFill, true);
            else
            {
                Texture2D blank = art != null ? art.blankCard : null;
                GUI.DrawTexture(rect, blank != null ? blank : Texture2D.whiteTexture, ScaleMode.StretchToFill, true);
                DrawFaceSymbols(rect, card, art);
            }

            if (selected)
            {
                float pulse = 0.14f + 0.10f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f));
                GUI.color = new Color(0.36f, 0.76f, 0.82f, pulse);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
        }

        if (tint.a > 0.005f) { GUI.color = tint; GUI.DrawTexture(rect, Texture2D.whiteTexture); }

        Color border = selected ? new Color(0.42f, 0.82f, 0.86f)
            : (selectable && hovered) ? new Color(0.66f, 0.90f, 0.92f)
            : faceDown ? new Color(0.75f, 0.82f, 0.92f)
            : new Color(0.14f, 0.14f, 0.14f);
        DrawBorder(rect, border, selected ? 2.5f : (selectable && hovered) ? 2f : 1.5f);
        GUI.color = prev;
    }

    private static void DrawFaceSymbols(Rect rect, Card card, CardArt art)
    {
        EnsureStyles();
        bool red = card.suit == Suit.Hearts || card.suit == Suit.Diamonds;
        Color symColor = red ? new Color(0.76f, 0.09f, 0.13f) : new Color(0.10f, 0.11f, 0.13f);
        int cornerSize = Mathf.Clamp(Mathf.RoundToInt(rect.width * 0.28f), 10, 16);
        rankStyle.fontSize = suitStyle.fontSize = cornerSize;
        rankStyle.normal.textColor = suitStyle.normal.textColor = centerStyle.normal.textColor = symColor;

        float inset = Mathf.Max(3f, rect.width * 0.08f);
        float cw = rect.width * 0.34f, ch = rect.height * 0.26f;
        var rankRect = new Rect(rect.x + inset, rect.y + inset, cw, ch);
        var suitRect = new Rect(rect.xMax - cw - inset, rect.y + inset, cw, ch);
        var centerRect = new Rect(rect.x + rect.width * 0.12f, rect.y + rect.height * 0.31f, rect.width * 0.76f, rect.height * 0.58f);

        Texture2D rankTex = art != null ? art.RankSymbol(card) : null;
        Texture2D suitTex = art != null ? art.SuitSymbol(card) : null;
        string rankText = card.RankSymbol();

        if (rankTex == null && suitTex == null)
            GUI.Label(new Rect(rect.x + inset, rect.y + inset, rect.width * 0.78f, ch), $"{card.SuitSymbol()} {rankText}", rankStyle);
        else
        {
            if (rankTex != null) GUI.DrawTexture(rankRect, rankTex, ScaleMode.ScaleToFit, true);
            else GUI.Label(rankRect, rankText, rankStyle);
            if (suitTex != null) GUI.DrawTexture(suitRect, suitTex, ScaleMode.ScaleToFit, true);
            else GUI.Label(suitRect, card.SuitSymbol(), suitStyle);
        }

        if (suitTex != null) GUI.DrawTexture(centerRect, suitTex, ScaleMode.ScaleToFit, true);
        else { centerStyle.fontSize = Mathf.Max(16, Mathf.RoundToInt(rect.height * 0.40f)); GUI.Label(centerRect, card.SuitSymbol(), centerStyle); }
    }

    private static void EnsureStyles()
    {
        if (rankStyle != null) return;
        rankStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, fontSize = 14, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
        suitStyle = new GUIStyle(rankStyle) { alignment = TextAnchor.UpperRight };
        centerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 30, fontStyle = FontStyle.Bold };
        backStyle = new GUIStyle(centerStyle) { fontSize = 22 };
        backStyle.normal.textColor = Color.white;
    }

    // Obsługa kliknięcia lub przeciągnięcia myszką po kilku kartach (np. przy wyborze kart do wymiany)
    private static bool ProcessSelectionInput(Rect cardRect, int dragGroup, int cardIndex, out bool dragSelected)
    {
        dragSelected = false;
        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive, cardRect);

        if (e.type == EventType.MouseDown && e.button == 0 && cardRect.Contains(e.mousePosition))
        {
            GUIUtility.hotControl = id;
            activeDragGroup = dragGroup;
            activeDragStartIndex = lastDragIndex = cardIndex;
            activeDragMoved = false;
            dragStartPosition = e.mousePosition;
            e.Use();
            return false;
        }
        if (e.type == EventType.MouseDrag && GUIUtility.hotControl != 0 && activeDragGroup == dragGroup)
        {
            if (!activeDragMoved && (e.mousePosition - dragStartPosition).sqrMagnitude >= 64f) activeDragMoved = true;
            if (activeDragMoved)
            {
                if (cardIndex == activeDragStartIndex) dragSelected = true;
                if (cardRect.Contains(e.mousePosition) && lastDragIndex != cardIndex) { dragSelected = true; lastDragIndex = cardIndex; }
            }
            return false;
        }
        if (e.type == EventType.MouseUp && GUIUtility.hotControl == id)
        {
            bool clicked = !activeDragMoved && cardRect.Contains(e.mousePosition);
            GUIUtility.hotControl = 0;
            activeDragGroup = activeDragStartIndex = lastDragIndex = -1;
            activeDragMoved = false;
            e.Use();
            return clicked;
        }
        return false;
    }

    public static void DrawBorder(Rect rect, Color color, float thickness)
    {
        Color prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    // Prostokąt środka wachlarzyka muck obok talii - wspólny dla rysowania kupki i animacji lotu odrzuconych kart
    public static Rect MuckRect(Rect deckRect)
    {
        float w = deckRect.width, h = deckRect.height;
        return new Rect(deckRect.x - w * 1.4f, deckRect.center.y - h * 0.5f, w, h);
    }

    // Wachlarzyk odrzuconych kart (muck) obok talii - zakryte, lekko obrócone względem siebie
    public static void DrawMuckPile(Rect deckRect, int cardCount, CardArt art)
    {
        if (cardCount <= 0 || Event.current.type != EventType.Repaint) return;

        int drawn = System.Math.Min(cardCount, 8); // rysujemy max 8 kart żeby wachlarz nie był za szeroki
        float spread = System.Math.Min(drawn - 1, 7) * 6f; // całkowity kąt rozrzutu w stopniach
        float cardW = deckRect.width, cardH = deckRect.height;

        // Kupka leży po lewej stronie talii
        Rect mid = MuckRect(deckRect);
        float cx = mid.x;
        float cy = mid.center.y;

        for (int i = 0; i < drawn; i++)
        {
            float angle = drawn == 1 ? 0f : Mathf.Lerp(-spread * 0.5f, spread * 0.5f, (float)i / (drawn - 1));
            Matrix4x4 prev = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, new Vector2(cx + cardW * 0.5f, cy + cardH * 0.5f));
            Rect r = new Rect(cx, cy - cardH * 0.5f, cardW, cardH);
            DrawBackBody(r, art);
            DrawBorder(r, new Color(0.55f, 0.50f, 0.44f, 0.55f), 1.2f);
            GUI.matrix = prev;
        }
    }

    // Animacja tasowania po powrocie kart - karty migają w talii (progress 0..1 przez ShuffleDuration sekund)
    public static void DrawShuffleAnimation(Rect deckRect, CardArt art, float progress)
    {
        if (Event.current.type != EventType.Repaint || progress <= 0f) return;

        // 6 kart "podskakuje" z talii i wraca, jedna po drugiej, przez cały czas animacji
        const int flyCount = 6;
        float cardW = deckRect.width * 0.92f, cardH = cardW * 1.42f;

        for (int i = 0; i < flyCount; i++)
        {
            float cardStart = (float)i / flyCount;
            float cardEnd = cardStart + 2f / flyCount;
            float t = Mathf.Clamp01((progress - cardStart) / (cardEnd - cardStart));
            if (t <= 0f || t >= 1f) continue;

            // Karta wyskakuje w górę i wraca do talii łukiem
            float arc = Mathf.Sin(t * Mathf.PI);
            float offsetX = Mathf.Sin(t * Mathf.PI * 2f + i) * deckRect.width * 0.6f;
            float offsetY = -arc * deckRect.height * 1.8f;
            float alpha = arc > 0.08f ? 1f : arc / 0.08f;

            float cx = deckRect.center.x + offsetX;
            float cy = deckRect.center.y + offsetY;
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Rect r = new Rect(cx - cardW * 0.5f, cy - cardH * 0.5f, cardW, cardH);
            DrawBackBody(r, art);
            DrawBorder(r, new Color(0.82f, 0.74f, 0.58f, 0.72f * alpha), 1.4f);
            GUI.color = prev;
        }
    }
}

// Stonowana paleta pasująca do drewnianej kajuty pirackiej
public static class CasinoPalette
{
    public static readonly Color Parchment = new Color(0.93f, 0.89f, 0.78f);
    public static readonly Color Brass = new Color(0.82f, 0.66f, 0.34f);
    public static readonly Color SageGreen = new Color(0.38f, 0.68f, 0.44f);
    public static readonly Color SeaTeal = new Color(0.38f, 0.72f, 0.76f);
    public static readonly Color Crimson = new Color(0.72f, 0.28f, 0.24f);
    public static readonly Color OakDark = new Color(0.11f, 0.08f, 0.06f, 0.84f);
}

// Wspólne elementy interfejsu dla wszystkich 3 gier (przyciski, ramki miejsc, paski, wskaźnik faz)
public static class CasinoVisualsGUI
{
    // Jeden wspólny skaler dla wszystkich elementów UI - przyciski, fonty i odstępy rosną/maleją razem z ekranem.
    // Na dolnym progu trzymamy 0.9, bo na Steam Decku (800p) mniejsze wartości robiły przyciski i napisy za małe.
    public static float UiScale => Mathf.Clamp(Screen.height / 1080f, 0.9f, 1.5f);

    private sealed class SeatAnimState { public float activeWeight, dimWeight, winWeight, negWeight, lastRepaintAt; }
    private sealed class ActionAnimState { public float enabledWeight, hoverWeight, lastRepaintAt; }

    private static readonly Dictionary<object, SeatAnimState> seatStates = new Dictionary<object, SeatAnimState>();
    private static readonly Dictionary<object, ActionAnimState> actionStates = new Dictionary<object, ActionAnimState>();
    private static GUIStyle pillStyle, nameStyle, actionLabelStyle, keyHintStyle;

    private static GUIStyle MakeStyle(TextAnchor align, FontStyle font, int size) =>
        new GUIStyle(GUI.skin.label) { alignment = align, fontStyle = font, fontSize = size, clipping = TextClipping.Clip };

    private static void EnsureStyles()
    {
        if (pillStyle != null) return;
        pillStyle = MakeStyle(TextAnchor.MiddleCenter, FontStyle.Bold, 13);
        nameStyle = MakeStyle(TextAnchor.MiddleLeft, FontStyle.Bold, 15);
        actionLabelStyle = MakeStyle(TextAnchor.MiddleCenter, FontStyle.Bold, 15);
        keyHintStyle = MakeStyle(TextAnchor.LowerRight, FontStyle.Normal, 11);
    }

    public static bool DrawActionSlot(object key, string label, string keyHint, bool enabled, Color accentColor, float width = 0f, float height = 40f)
    {
        Rect rect = width > 0f
            ? GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height))
            : GUILayoutUtility.GetRect(0f, height, GUILayout.ExpandWidth(true), GUILayout.Height(height));
        return DrawActionButton(rect, key, label, keyHint, enabled, accentColor);
    }

    // Przycisk akcji który nigdy nie znika - płynnie się podświetla jak można go użyć i wyszarza jak nie można
    public static bool DrawActionButton(Rect rect, object key, string label, string keyHint, bool enabled, Color accentColor)
    {
        bool clicked = enabled && GUI.enabled && rect.width > 1f && GUI.Button(rect, GUIContent.none, GUIStyle.none);

        if (!actionStates.TryGetValue(key, out ActionAnimState state))
            actionStates[key] = state = new ActionAnimState { enabledWeight = enabled ? 1f : 0f, lastRepaintAt = Time.unscaledTime };

        if (Event.current.type != EventType.Repaint || rect.width <= 1f) return clicked;

        EnsureStyles();
        float now = Time.unscaledTime;
        float speed = Mathf.Clamp01(Mathf.Clamp(now - state.lastRepaintAt, 0f, 0.1f) * 12f);
        state.lastRepaintAt = now;

        bool hovered = enabled && GUI.enabled && rect.Contains(Event.current.mousePosition);
        state.enabledWeight = Mathf.Lerp(state.enabledWeight, enabled ? 1f : 0f, speed);
        state.hoverWeight = Mathf.Lerp(state.hoverWeight, hovered ? 1f : 0f, speed);

        Color prev = GUI.color;
        Color disabledBg = new Color(0.10f, 0.08f, 0.06f, 0.58f);
        Color enabledBg = new Color(Mathf.Lerp(0.14f, accentColor.r * 0.40f, 0.75f), Mathf.Lerp(0.11f, accentColor.g * 0.36f, 0.75f), Mathf.Lerp(0.08f, accentColor.b * 0.32f, 0.75f), 0.92f);
        Color hoverBg = new Color(Mathf.Lerp(0.18f, accentColor.r * 0.54f, 0.82f), Mathf.Lerp(0.14f, accentColor.g * 0.48f, 0.82f), Mathf.Lerp(0.10f, accentColor.b * 0.42f, 0.82f), 0.97f);

        GUI.color = Color.Lerp(disabledBg, Color.Lerp(enabledBg, hoverBg, state.hoverWeight), state.enabledWeight);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);

        Color border = Color.Lerp(new Color(0.34f, 0.29f, 0.24f, 0.28f), new Color(accentColor.r, accentColor.g, accentColor.b, 0.78f + 0.20f * state.hoverWeight), state.enabledWeight);
        CardDisplayGUI.DrawBorder(rect, border, state.enabledWeight > 0.35f ? 1.5f : 1f);

        GUI.color = Color.white;
        actionLabelStyle.normal.textColor = Color.Lerp(new Color(0.46f, 0.43f, 0.38f, 0.62f), CasinoPalette.Parchment, state.enabledWeight);
        Rect labelRect = string.IsNullOrEmpty(keyHint) ? rect : new Rect(rect.x + 4f, rect.y, rect.width - 8f, rect.height - 4f);
        GUI.Label(labelRect, label, actionLabelStyle);

        if (!string.IsNullOrEmpty(keyHint))
        {
            keyHintStyle.normal.textColor = Color.Lerp(new Color(0.46f, 0.43f, 0.38f, 0.36f), new Color(0.86f, 0.80f, 0.64f, 0.72f), state.enabledWeight);
            GUI.Label(new Rect(rect.x, rect.y, rect.width - 5f, rect.height - 2f), $"[{keyHint}]", keyHintStyle);
        }

        GUI.color = prev;
        return clicked;
    }

    public static void DrawSeatFrame(Rect rect, object seatKey, bool isActive, bool isHuman, bool isDimmed, bool isWinner, bool isNegative, Color? customActiveColor = null)
    {
        if (!seatStates.TryGetValue(seatKey, out SeatAnimState state))
            seatStates[seatKey] = state = new SeatAnimState { lastRepaintAt = Time.unscaledTime };

        if (Event.current.type != EventType.Repaint) return;

        float now = Time.unscaledTime;
        float t = Mathf.Clamp01(Mathf.Clamp(now - state.lastRepaintAt, 0f, 0.1f) * 10f);
        state.lastRepaintAt = now;
        state.activeWeight = Mathf.Lerp(state.activeWeight, isActive ? 1f : 0f, t);
        state.dimWeight = Mathf.Lerp(state.dimWeight, isDimmed ? 1f : 0f, t);
        state.winWeight = Mathf.Lerp(state.winWeight, isWinner ? 1f : 0f, t);
        state.negWeight = Mathf.Lerp(state.negWeight, isNegative ? 1f : 0f, t);

        Color prev = GUI.color;
        float pulse = 0.75f + 0.25f * (0.5f + 0.5f * Mathf.Sin(now * 4.5f));
        Color activeBg = customActiveColor.HasValue
            ? new Color(customActiveColor.Value.r * 0.28f, customActiveColor.Value.g * 0.28f, customActiveColor.Value.b * 0.28f, 0.60f)
            : (isHuman ? new Color(0.10f, 0.22f, 0.14f, 0.58f) : new Color(0.18f, 0.14f, 0.07f, 0.56f));
        Color activeBorder = customActiveColor.HasValue
            ? new Color(customActiveColor.Value.r, customActiveColor.Value.g, customActiveColor.Value.b, 0.92f)
            : (isHuman ? new Color(0.56f, 0.80f, 0.44f, 0.88f) : new Color(0.86f, 0.68f, 0.34f, 0.88f));

        Color bg = new Color(0.05f, 0.11f, 0.08f, 0.36f);
        bg = Color.Lerp(bg, new Color(0.03f, 0.06f, 0.04f, 0.54f), state.dimWeight);
        bg = Color.Lerp(bg, new Color(0.18f, 0.07f, 0.06f, 0.50f), state.negWeight);
        bg = Color.Lerp(bg, activeBg, state.activeWeight * pulse);
        bg = Color.Lerp(bg, new Color(0.18f, 0.24f, 0.10f, 0.64f), state.winWeight);
        GUI.color = bg;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);

        Color border = new Color(1f, 1f, 1f, 0.04f);
        border = Color.Lerp(border, new Color(0.30f, 0.30f, 0.28f, 0.10f), state.dimWeight);
        border = Color.Lerp(border, new Color(0.72f, 0.28f, 0.24f, 0.52f), state.negWeight);
        border = Color.Lerp(border, activeBorder, state.activeWeight * pulse);
        border = Color.Lerp(border, new Color(0.90f, 0.76f, 0.34f, 0.95f), state.winWeight);
        if (border.a > 0.05f)
            CardDisplayGUI.DrawBorder(rect, border, state.activeWeight > 0.2f || state.winWeight > 0.2f ? 1.8f : 1f);
        GUI.color = prev;
    }

    public static void DrawPill(Rect rect, string text, Color bg, Color fg, int fontSize = 12)
    {
        if (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout) return;
        EnsureStyles();
        Color prev = GUI.color;
        GUI.color = bg;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        pillStyle.fontSize = fontSize + 1; // pigułki mają stałą wysokość, więc tekst dokładamy żeby był czytelny
        pillStyle.normal.textColor = fg;
        GUI.color = Color.white;
        GUI.Label(rect, text, pillStyle);
        GUI.color = prev;
    }

    public static void DrawSeatHeader(Rect rect, string name, Color nameColor, string rightText, Color rightColor)
    {
        EnsureStyles();
        Color prev = GUI.color;
        GUI.color = Color.white;
        nameStyle.alignment = TextAnchor.MiddleLeft;
        nameStyle.normal.textColor = nameColor;
        GUI.Label(new Rect(rect.x, rect.y, rect.width * 0.58f, rect.height), name, nameStyle);

        if (!string.IsNullOrEmpty(rightText))
        {
            nameStyle.alignment = TextAnchor.MiddleRight;
            nameStyle.normal.textColor = rightColor;
            GUI.Label(new Rect(rect.x + rect.width * 0.55f, rect.y, rect.width * 0.45f, rect.height), rightText, nameStyle);
        }
        GUI.color = prev;
    }

    public static void DrawProgressBar(Rect rect, float progress, float? markerProgress, Color fillColor, Color bgColor)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color prev = GUI.color;
        GUI.color = bgColor;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        if (progress > 0f)
        {
            GUI.color = fillColor;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(progress), rect.height), Texture2D.whiteTexture);
        }
        if (markerProgress.HasValue)
        {
            float mx = rect.x + rect.width * Mathf.Clamp01(markerProgress.Value);
            GUI.color = new Color(1f, 0.92f, 0.45f, 0.9f);
            GUI.DrawTexture(new Rect(mx - 1f, rect.y - 1f, 2f, rect.height + 2f), Texture2D.whiteTexture);
        }
        CardDisplayGUI.DrawBorder(rect, new Color(0.85f, 0.78f, 0.64f, 0.16f), 1f);
        GUI.color = prev;
    }

    public static void DrawPhaseSteps(Rect rect, string[] steps, int activeIndex, bool allDone, Color? customActiveColor = null)
    {
        if (steps == null || steps.Length == 0) return;
        float gap = 6f;
        float stepW = (rect.width - gap * (steps.Length - 1)) / steps.Length;
        for (int i = 0; i < steps.Length; i++)
        {
            bool completed = allDone || i < activeIndex;
            bool active = !allDone && i == activeIndex;
            Color activeBg = customActiveColor ?? new Color(0.76f, 0.60f, 0.24f, 0.90f);
            Color bg = active ? new Color(activeBg.r, activeBg.g, activeBg.b, 0.92f)
                : completed ? new Color(0.22f, 0.42f, 0.28f, 0.78f)
                : new Color(0.08f, 0.11f, 0.09f, 0.65f);
            Color fg = active ? new Color(0.10f, 0.07f, 0.04f) : completed ? CasinoPalette.Parchment : new Color(0.58f, 0.62f, 0.56f);
            DrawPill(new Rect(rect.x + i * (stepW + gap), rect.y, stepW, rect.height), steps[i], bg, fg, 11);
        }
    }
}

// Tymczasowy przycisk do testowania Luck Boosta (potem do zastąpienia np. piciem piwa/wódki na statku)
public static class CasinoLuckBoostGUI
{
    public static void DrawToggle(GUIStyle buttonStyle)
    {
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        DrawToggleInline(buttonStyle);
        GUILayout.EndHorizontal();
    }

    public static void DrawToggleInline(GUIStyle buttonStyle = null)
    {
        bool active = CasinoLuckBoost.IsEnabled;
        string label = $"Luck x{CasinoLuckBoost.ActiveMultiplier:0.##}: {(active ? "ON" : "OFF")}";
        float s = CasinoVisualsGUI.UiScale;
        // Toggle jest szerszy niż wylicza zawartość, żeby napis nie był ucinany
        Rect rect = GUILayoutUtility.GetRect(170f * s, 30f * s, GUILayout.Width(170f * s), GUILayout.Height(30f * s));
        Color accent = active ? CasinoPalette.Brass : new Color(0.45f, 0.42f, 0.36f);
        bool prev = GUI.enabled;
        GUI.enabled = true;
        if (CasinoVisualsGUI.DrawActionButton(rect, "global_luck_toggle", label, null, true, accent))
            CasinoLuckBoost.Toggle();
        GUI.enabled = prev;
    }
}
