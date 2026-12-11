using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Obsługa stołu Pokera (5-Card Draw): stół, talia, wymiana kart kliknięciem/przeciągnięciem i sloty akcji
public class PokerTester : MonoBehaviour
{
    private static int nextDragGroupId;
    private static readonly string[] PhaseLabels = { "1", "↻", "2", "★" };

    [Header("Card Assets")]
    public CardArt cardArt;

    [Header("Integration (3D Table / Standalone Scene)")]
    [Tooltip("Scena do której wraca przycisk wyjścia, jeśli nie używamy GameSelector ani OnExitRequested.")]
    public string returnSceneName = "CasinoTest";
    public Action OnExitRequested;

    [Header("Temporary Test Settings")]
    public GameSelector selector;
    public bool showTemporaryLuckToggle = true;
    public bool showExitButton = true;

    private readonly PokerGame game = new PokerGame();
    private readonly HumanPokerPlayer human = new HumanPokerPlayer { name = "Kajtek", chips = 1000 };
    private readonly CarefulPokerAI ai1 = new CarefulPokerAI { name = "Ostrożny", chips = 1000 };
    private readonly RiskyPokerAI ai2 = new RiskyPokerAI { name = "Ryzykant", chips = 1000 };

    private readonly HashSet<int> selectedForDiscard = new HashSet<int>();
    private float humanActionPauseTimer;
    private float returnTimer;   // ile czasu zostało animacji powrotu kart (CardReturnDuration)
    private float shuffleTimer;  // ile czasu zostało animacji tasowania (ShuffleDuration)
    private bool animQueued;     // czy animacja jest w toku (zablokuj CanStartHand przez grę)
    private Rect lastDeckRect, lastMuckRect; // pozycje talii i kupki z ostatniej klatki rysowania
    private int muckSeen;        // ile kart z muck już obsłużyliśmy animacją lotu
    private bool pendingStart;   // czy po animacji powrotu+tasiowania ma ruszyć rozdanie nowej ręki
    private int dragGroupId;
    private bool playersInitialized, wasHidden = true;
    private GUIStyle headerStyle;

    public void OpenGame() { StartGame(); enabled = true; }
    public void CloseGame() => enabled = false;

    private bool CanExit =>
        showExitButton && (OnExitRequested != null || selector != null
            || (!string.IsNullOrEmpty(returnSceneName) && Application.CanStreamedLevelBeLoaded(returnSceneName)));

    private void ExitGame()
    {
        if (OnExitRequested != null) OnExitRequested.Invoke();
        else if (selector != null) selector.ReturnToSelection();
        else if (!string.IsNullOrEmpty(returnSceneName) && Application.CanStreamedLevelBeLoaded(returnSceneName))
            SceneManager.LoadScene(returnSceneName);
    }

    void Awake()
    {
        dragGroupId = ++nextDragGroupId;
        StartGame();
    }

    public void StartGame()
    {
        if (playersInitialized) return;
        game.players.Add(human);
        game.players.Add(ai1);
        game.players.Add(ai2);
        playersInitialized = true;
    }

    void Update()
    {
        humanActionPauseTimer = Mathf.Max(0f, humanActionPauseTimer - Time.deltaTime);
        if (selector != null && selector.showSelection) { wasHidden = true; return; }
        if (wasHidden) { wasHidden = false; selectedForDiscard.Clear(); }

        // Nowo odrzucone karty (swoje i botów) od razu lecą na kupkę muck
        if (lastDeckRect.width > 1f && game.muckCards.Count > muckSeen)
        {
            var fresh = game.muckCards.GetRange(muckSeen, game.muckCards.Count - muckSeen);
            muckSeen = game.muckCards.Count;
            // Karta leci z miejsca w ręce gdzie leżała (pozycję trzyma lastCardRects) na kupkę muck
            CardDisplayGUI.RegisterCardFlight(fresh, CardDisplayGUI.MuckRect(lastDeckRect), lastDeckRect);
        }

        // Faza 1 - karty lecą do talii
        if (returnTimer > 0f)
        {
            returnTimer = Mathf.Max(0f, returnTimer - Time.deltaTime);
            if (returnTimer <= 0f) shuffleTimer = CardDisplayGUI.ShuffleDuration;
            return; // nie tykamy shuffleTimer dopóki trwa powrót
        }

        // Faza 2 - tasowanie, a po nim właściwe rozdanie nowej ręki
        if (shuffleTimer > 0f)
        {
            shuffleTimer = Mathf.Max(0f, shuffleTimer - Time.deltaTime);
            game.ShuffleProgress = 1f - shuffleTimer / CardDisplayGUI.ShuffleDuration;
            if (shuffleTimer <= 0f)
            {
                game.ShuffleProgress = 0f;
                if (pendingStart) { pendingStart = false; DealNewHand(); }
            }
        }

        game.Tick(Time.deltaTime);
        ReadKeys();
    }

    void OnGUI()
    {
        if (selector != null && selector.showSelection) return;

        // Wspólny skaler UI - ten sam dla wszystkich gier kasynowych
        float s = CasinoVisualsGUI.UiScale;

        if (headerStyle == null)
        {
            headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            headerStyle.normal.textColor = CasinoPalette.Parchment;
        }
        headerStyle.fontSize = Mathf.RoundToInt(18f * s);

        float margin = Mathf.Round(12f * s);
        float topH = Mathf.Round(32f * s);
        float botH = Mathf.Round(42f * s);
        float panelW = Mathf.Max(1f, Screen.width - margin * 2f);
        float panelH = Mathf.Max(1f, Screen.height - margin * 2f);
        float tableH = Mathf.Max(200f, panelH - topH - botH - Mathf.Round(16f * s));

        GUILayout.BeginArea(new Rect(margin, margin, panelW, panelH));

        DrawTopBar(s);
        GUILayout.Space(Mathf.Round(6f * s));
        DrawPokerTable(panelW, tableH, s);
        GUILayout.Space(Mathf.Round(8f * s));
        DrawBottomActionBar(s);

        GUILayout.EndArea();
    }

    private void DrawTopBar(float s)
    {
        GUILayout.BeginHorizontal(GUILayout.Height(Mathf.Round(32f * s)));
        if (CanExit && CasinoVisualsGUI.DrawActionSlot("pk_exit", "←", null, game.CanStartHand, CasinoPalette.Brass, Mathf.Round(44f * s), Mathf.Round(30f * s)))
            ExitGame();

        GUILayout.FlexibleSpace();
        string info = game.pot > 0 ? $"Pula: {game.pot}$   Stawka: {game.currentBet}$" : $"Stawka: {game.bigBlind}$";
        GUILayout.Label(info, headerStyle, GUILayout.Height(Mathf.Round(30f * s)));
        GUILayout.FlexibleSpace();

        if (showTemporaryLuckToggle) CasinoLuckBoostGUI.DrawToggleInline();
        GUILayout.EndHorizontal();
    }

    private void DrawPokerTable(float panelW, float tableH, float s)
    {
        Rect table = GUILayoutUtility.GetRect(panelW, tableH, GUILayout.ExpandWidth(true), GUILayout.Height(tableH));
        CardDisplayGUI.DrawTableBackground(table);

        // Talia na górnym środku stołu między AI (jak ją klikniesz, rozdaje albo wymienia wybrane karty)
        float deckW = Mathf.Clamp(table.width * 0.068f, 30f, 46f), deckH = deckW * 1.42f;
        Rect deckRect = new Rect(table.center.x - deckW * 0.5f, table.y + table.height * 0.24f - deckH * 0.5f, deckW, deckH);
        lastDeckRect = deckRect;
        lastMuckRect = CardDisplayGUI.MuckRect(deckRect);

        // Karty powracające do talii rysujemy po stole a przed talią, żeby leciały "na" nią
        CardDisplayGUI.DrawReturningCards(cardArt);

        bool canDeal = game.CanStartHand && game.players.Count(p => p.chips > 0) >= 2;
        bool canDraw = game.WaitingForDiscard(human) && selectedForDiscard.Count > 0;
        if (CardDisplayGUI.DrawDeckStack(deckRect, cardArt, 3, humanActionPauseTimer <= 0f && (canDeal || canDraw), canDraw ? CasinoPalette.SeaTeal : (Color?)null))
        {
            if (canDeal) StartNewHand();
            else if (canDraw) ApplyHumanDiscard();
        }

        // Wachlarzyk odrzuconych kart obok talii (animacja tasowania zakrywa go gdy wraca)
        CardDisplayGUI.DrawMuckPile(deckRect, HideTableCards ? 0 : game.MuckCount, cardArt);
        if (game.ShuffleProgress > 0f)
            CardDisplayGUI.DrawShuffleAnimation(deckRect, cardArt, game.ShuffleProgress);

        DrawPokerSeat(new Rect(table.x + table.width * 0.025f, table.y + table.height * 0.04f, table.width * 0.405f, table.height * 0.41f), ai1, deckRect);
        DrawPokerSeat(new Rect(table.x + table.width * 0.57f, table.y + table.height * 0.04f, table.width * 0.405f, table.height * 0.41f), ai2, deckRect);
        DrawTableCenter(new Rect(table.x + table.width * 0.20f, table.y + table.height * 0.465f, table.width * 0.60f, table.height * 0.085f));
        DrawPokerSeat(new Rect(table.x + table.width * 0.17f, table.y + table.height * 0.56f, table.width * 0.66f, table.height * 0.40f), human, deckRect);
    }

    // Po powrocie kart do talii i tasowaniu stare karty znikają ze stołu aż do nowej ręki
    private bool HideTableCards => animQueued && game.phase == PokerPhase.Finished;

    private void DrawTableCenter(Rect centerRect)
    {
        float stepW = Mathf.Min(200f, centerRect.width * 0.55f), stepH = Mathf.Min(24f, centerRect.height);
        float potW = Mathf.Min(110f, centerRect.width * 0.35f);
        bool showPot = game.pot > 0;
        float startX = centerRect.center.x - (showPot ? stepW + potW + 10f : stepW) * 0.5f;
        float y = centerRect.center.y - stepH * 0.5f;

        if (game.phase != PokerPhase.Idle)
        {
            int step = game.phase is PokerPhase.Dealing or PokerPhase.FirstBetting ? 0
                : game.phase == PokerPhase.Draw ? 1 : game.phase == PokerPhase.SecondBetting ? 2 : 3;
            CasinoVisualsGUI.DrawPhaseSteps(new Rect(startX, y, stepW, stepH), PhaseLabels, step,
                game.phase == PokerPhase.Finished, game.phase == PokerPhase.Draw ? CasinoPalette.SeaTeal : (Color?)null);
        }

        if (showPot)
            CasinoVisualsGUI.DrawPill(new Rect(startX + stepW + 10f, y, potW, stepH), $"{game.pot}$",
                new Color(0.10f, 0.22f, 0.14f, 0.90f), new Color(1f, 0.88f, 0.38f), 13);
    }

    private void DrawPokerSeat(Rect seatRect, PokerPlayer player, Rect deckRect)
    {
        bool isHuman = player is HumanPokerPlayer;
        bool decisionPhase = (game.phase is PokerPhase.FirstBetting or PokerPhase.Draw or PokerPhase.SecondBetting)
            && game.players.Count(p => !p.folded) > 1;
        bool isTurn = decisionPhase && !game.IsTransitionPending && game.ActivePlayer == player;
        bool isDrawTurn = isTurn && game.phase == PokerPhase.Draw;
        bool isWin = game.phase == PokerPhase.Finished && game.lastPayouts.TryGetValue(player, out int winAmt) && winAmt > 0;
        bool isDim = (decisionPhase && !isTurn && !player.folded) || (game.phase == PokerPhase.Finished && !isWin && !player.folded);

        CasinoVisualsGUI.DrawSeatFrame(seatRect, player, isTurn, isHuman, isDim, isWin, player.folded,
            isDrawTurn ? CasinoPalette.SeaTeal : (Color?)null);

        Color nameColor = player.folded ? new Color(1f, 0.55f, 0.55f)
            : isDrawTurn ? new Color(0.68f, 0.92f, 0.95f)
            : isWin ? new Color(1f, 0.92f, 0.45f) : CasinoPalette.Parchment;

        string role = player.isDealer ? " [D]" : player.isSmallBlind ? " [SB]" : player.isBigBlind ? " [BB]" : "";
        CasinoVisualsGUI.DrawSeatHeader(new Rect(seatRect.x + 8f, seatRect.y + 4f, seatRect.width - 16f, 22f),
            player.name + role, nameColor, $"{player.chips}$", new Color(0.75f, 0.95f, 0.78f));

        DrawSeatStatusPill(seatRect, player, isWin);
        if (player.hand.Count == 0 || HideTableCards) return;

        bool canSelect = isHuman && humanActionPauseTimer <= 0f && game.WaitingForDiscard(human);
        bool faceDown = !isHuman && game.phase != PokerPhase.Showdown && game.phase != PokerPhase.Finished;
        float pulse = 0.04f + 0.05f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));

        Color tint = player.folded ? new Color(0.75f, 0.10f, 0.10f, 0.42f)
            : isWin ? new Color(0.95f, 0.85f, 0.25f, 0.10f)
            : isTurn ? (isDrawTurn ? new Color(0.36f, 0.72f, 0.78f, pulse) : new Color(0.25f, 0.85f, 0.35f, pulse))
            : (decisionPhase || game.phase == PokerPhase.Finished) && !isTurn ? new Color(0.08f, 0.08f, 0.08f, 0.45f)
            : Color.clear;

        float availH = seatRect.height - 54f;
        float cardW = Mathf.Clamp(Mathf.Min((seatRect.width - 28f) / 5.4f, availH / 1.42f), 22f, 62f);
        float cardH = cardW * 1.42f;
        float startX = seatRect.x + (seatRect.width - (player.hand.Count * cardW + (player.hand.Count - 1) * 4f)) * 0.5f;
        float cardY = seatRect.y + 30f + Mathf.Max(0f, (availH - cardH) * 0.5f);

        for (int i = 0; i < player.hand.Count; i++)
        {
            var cardRect = new Rect(startX + i * (cardW + 4f), cardY, cardW, cardH);
            bool selected = game.phase == PokerPhase.Draw && (isHuman ? selectedForDiscard.Contains(i) : player.cardsToDiscard.Contains(i));
            bool clicked = CardDisplayGUI.DrawCardAt(player.hand[i], cardArt, faceDown, canSelect, selected, cardRect, out bool dragged, dragGroupId, i, tint, deckRect);
            if (clicked && !selectedForDiscard.Remove(i) && selectedForDiscard.Count < 4) selectedForDiscard.Add(i);
            if (dragged && selectedForDiscard.Count < 4) selectedForDiscard.Add(i);
        }
    }

    private void DrawSeatStatusPill(Rect seatRect, PokerPlayer player, bool isWin)
    {
        float pillW = Mathf.Min(128f, seatRect.width - 16f);
        Rect pillRect = new Rect(seatRect.center.x - pillW * 0.5f, seatRect.yMax - 24f, pillW, 20f);

        if (game.phase == PokerPhase.Finished)
        {
            if (isWin && game.lastPayouts.TryGetValue(player, out int winAmt))
            {
                string handName = player.hand.Count == 5 && !player.folded ? $" · {PokerHand.Evaluate(player.hand).Name()}" : "";
                CasinoVisualsGUI.DrawPill(new Rect(seatRect.x + 12f, pillRect.y, seatRect.width - 24f, 20f),
                    $"+{winAmt}${handName}", new Color(0.18f, 0.52f, 0.22f, 0.95f), new Color(1f, 0.95f, 0.65f), 11);
            }
            else if (player.folded)
                CasinoVisualsGUI.DrawPill(pillRect, "PAS", new Color(0.55f, 0.14f, 0.14f, 0.85f), Color.white, 11);
            else if (player.hand.Count == 5)
                CasinoVisualsGUI.DrawPill(pillRect, PokerHand.Evaluate(player.hand).Name(), new Color(0.12f, 0.18f, 0.15f, 0.85f), new Color(0.85f, 0.90f, 0.86f), 11);
            return;
        }

        if (game.phase == PokerPhase.Showdown)
        {
            if (player.folded) CasinoVisualsGUI.DrawPill(pillRect, "PAS", new Color(0.55f, 0.14f, 0.14f, 0.85f), Color.white, 11);
            else if (player.hand.Count == 5) CasinoVisualsGUI.DrawPill(pillRect, PokerHand.Evaluate(player.hand).Name(), new Color(0.14f, 0.28f, 0.20f, 0.92f), Color.white, 11);
            return;
        }

        if (player.folded) { CasinoVisualsGUI.DrawPill(pillRect, "PAS", new Color(0.55f, 0.14f, 0.14f, 0.90f), Color.white, 11); return; }

        string text = FormatActionBadge(player);
        if (!string.IsNullOrEmpty(text))
        {
            Color bg = player.allIn ? new Color(0.62f, 0.34f, 0.08f, 0.92f)
                : (player.lastAction is PokerActionKind.Bet or PokerActionKind.Raise) ? new Color(0.56f, 0.42f, 0.08f, 0.92f)
                : new Color(0.10f, 0.20f, 0.15f, 0.85f);
            CasinoVisualsGUI.DrawPill(pillRect, text, bg, Color.white, 11);
        }
    }

    private string FormatActionBadge(PokerPlayer p)
    {
        if (p.allIn) return p.currentBet > 0 ? $"Va Banque {p.currentBet}$" : "Va Banque";
        return p.lastAction switch
        {
            PokerActionKind.SmallBlind => $"Mała ciemna {p.lastActionAmount}$",
            PokerActionKind.BigBlind => $"Duża ciemna {p.lastActionAmount}$",
            PokerActionKind.Check => "Czeka (0$)",
            PokerActionKind.Call => $"Wyrównał {p.currentBet}$",
            PokerActionKind.Bet => $"Postawił {p.currentBet}$",
            PokerActionKind.Raise => $"Podbił {p.currentBet}$",
            PokerActionKind.Fold => "PAS",
            PokerActionKind.Draw => $"↻ {p.lastActionAmount}",
            _ => p is HumanPokerPlayer && p.hand.Count == 5 ? PokerHand.Evaluate(p.hand).Name() : ""
        };
    }

    private void DrawBottomActionBar(float s)
    {
        bool canAct = humanActionPauseTimer <= 0f;
        bool bettingTurn = !game.IsTransitionPending && game.ActivePlayer is HumanPokerPlayer
            && (game.phase == PokerPhase.FirstBetting || game.phase == PokerPhase.SecondBetting);
        int toCall = Mathf.Max(0, game.currentBet - human.currentBet);
        int actualCall = Mathf.Min(toCall, human.chips);

        float slotH = Mathf.Round(40f * s);
        GUILayout.BeginHorizontal(GUILayout.Height(Mathf.Round(42f * s)));

        if (CasinoVisualsGUI.DrawActionSlot("pk_fold", "Pas", "F", canAct && bettingTurn, CasinoPalette.Crimson, 0f, slotH))
            ApplyHumanAction(-1, toCall);

        string callLabel = bettingTurn && toCall > 0
            ? (actualCall == human.chips ? $"Va Banque {actualCall}$" : $"Wyrównaj {actualCall}$") : "Czekam (0$)";
        if (CasinoVisualsGUI.DrawActionSlot("pk_call", callLabel, "C", canAct && bettingTurn, CasinoPalette.SageGreen, 0f, slotH))
            ApplyHumanAction(toCall, toCall);

        bool canRaise = bettingTurn && game.CanPlayerRaise(human);
        int maxBet = human.currentBet + human.chips;
        int raiseTo = Mathf.Min(game.MinimumRaiseTo, maxBet);
        string raiseLabel = !bettingTurn ? "Podbij"
            : raiseTo == maxBet ? $"Va Banque {raiseTo}$"
            : game.currentBet == 0 ? $"Postaw {raiseTo}$" : $"Podbij {raiseTo}$";
        if (CasinoVisualsGUI.DrawActionSlot("pk_raise", raiseLabel, "R", canAct && canRaise, CasinoPalette.Brass, 0f, slotH))
            ApplyHumanAction(raiseTo, toCall);

        if (game.CanStartHand)
        {
            bool canStart = game.players.Count(p => p.chips > 0) >= 2;
            if (CasinoVisualsGUI.DrawActionSlot("pk_draw_start", game.phase == PokerPhase.Finished ? "Nowa ręka" : "Rozdaj",
                "Spacja", canAct && canStart, CasinoPalette.SageGreen, 0f, slotH))
                StartNewHand();
        }
        else
        {
            string drawLabel = selectedForDiscard.Count == 0 ? "✓ Bez wymiany" : $"↻ Wymień ({selectedForDiscard.Count}/4)";
            if (CasinoVisualsGUI.DrawActionSlot("pk_draw_start", drawLabel, "D", canAct && game.WaitingForDiscard(human), CasinoPalette.SeaTeal, 0f, slotH))
                ApplyHumanDiscard();
        }

        GUILayout.EndHorizontal();
    }

    // Klik gracza w "Nowa ręka"/talię: jak na stole leżą karty to najpierw lecą do talii i tasujemy,
    // a prawdziwe rozdanie startuje dopiero po animacji (patrz DealNewHand w Update)
    private void StartNewHand()
    {
        if (!game.CanStartHand || animQueued) return;
        selectedForDiscard.Clear();

        if (game.phase == PokerPhase.Finished)
        {
            animQueued = true;
            pendingStart = true;
            var allCards = new System.Collections.Generic.List<Card>();
            foreach (var p in game.players) allCards.AddRange(p.hand);
            allCards.AddRange(game.muckCards); // kupka muck też wraca do talii
            Rect deckRect = lastDeckRect.width > 1f ? lastDeckRect
                : new Rect(Screen.width * 0.5f - 23f, Screen.height * 0.24f - 33f, 46f, 65f);
            Rect fallback = lastMuckRect.width > 1f ? lastMuckRect : deckRect;
            // Karty z muck nie mają własnego miejsca na stole - lecą z pozycji kupki
            Rect muckRect = CardDisplayGUI.MuckRect(deckRect);
            foreach (var card in game.muckCards) CardDisplayGUI.SetCardHomeRect(card, muckRect);
            // Każda karta leci z miejsca na stole gdzie leżała - pozycje zapamiętuje CardDisplayGUI
            CardDisplayGUI.RegisterCardFlight(allCards, deckRect, fallback);
            returnTimer = CardDisplayGUI.CardReturnDuration;
            game.ShuffleProgress = 0.001f;
            return;
        }

        DealNewHand();
    }

    private void DealNewHand()
    {
        muckSeen = 0;
        animQueued = false;
        game.StartNewHand();
        humanActionPauseTimer = CasinoGameTiming.ActionPause;
    }

    private void ApplyHumanDiscard()
    {
        if (!game.WaitingForDiscard(human)) return;
        var list = new List<int>(selectedForDiscard);
        selectedForDiscard.Clear();
        game.PerformDiscard(human, list);
        humanActionPauseTimer = CasinoGameTiming.ActionPause;
    }

    private void ApplyHumanAction(int action, int toCall)
    {
        game.ApplyAction(human, action, toCall);
        humanActionPauseTimer = CasinoGameTiming.ActionPause;
    }

    private void ReadKeys()
    {
        var k = Keyboard.current;
        if (k == null || humanActionPauseTimer > 0f) return;

        if (k.spaceKey.wasPressedThisFrame && game.CanStartHand) { StartNewHand(); return; }
        if (game.IsTransitionPending) return;

        if (game.WaitingForDiscard(human) && k.dKey.wasPressedThisFrame) ApplyHumanDiscard();
        if (!(game.ActivePlayer is HumanPokerPlayer) || (game.phase != PokerPhase.FirstBetting && game.phase != PokerPhase.SecondBetting))
            return;

        int toCall = Mathf.Max(0, game.currentBet - human.currentBet);
        if (k.fKey.wasPressedThisFrame) ApplyHumanAction(-1, toCall);
        if (k.cKey.wasPressedThisFrame) ApplyHumanAction(toCall, toCall);
        if (k.rKey.wasPressedThisFrame && game.CanPlayerRaise(human))
            ApplyHumanAction(Mathf.Min(game.MinimumRaiseTo, human.currentBet + human.chips), toCall);
    }
}
