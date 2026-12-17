using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Obsługa stołu Pokera (5-Card Draw): stół, talia, kupka zrzutu (muck), wspólny portfel Kajtka i sloty akcji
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
    private readonly HumanPokerPlayer human = new HumanPokerPlayer { name = "Kajtek", chips = CasinoSave.DefaultStartMoney };
    private readonly CarefulPokerAI ai1 = new CarefulPokerAI { name = "Ostrożny", chips = 1000 };
    private readonly RiskyPokerAI ai2 = new RiskyPokerAI { name = "Ryzykant", chips = 1000 };

    private readonly HashSet<int> selectedForDiscard = new HashSet<int>();
    private readonly List<Card> landedMuckCards = new List<Card>();
    private float humanActionPauseTimer;
    private float returnTimer;
    private float shuffleTimer;
    private bool animQueued;
    private Rect lastDeckRect;
    private int muckSeen;
    private int lastSyncedMoney = int.MinValue;
    private bool pendingStart;
    private int dragGroupId;
    private bool playersInitialized, wasHidden = true;

    public void OpenGame()
    {
        StartGame();
        SyncHumanFromSave();
        enabled = true;
    }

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
        SyncHumanFromSave();
    }

    void OnEnable()
    {
        if (playersInitialized && game.CanStartHand)
            SyncHumanFromSave();
    }

    public void StartGame()
    {
        if (playersInitialized) return;
        CasinoSave.EnsureLoaded();
        human.chips = CasinoSave.Money;
        lastSyncedMoney = human.chips;
        game.players.Add(human);
        game.players.Add(ai1);
        game.players.Add(ai2);
        playersInitialized = true;
    }

    private void SyncHumanFromSave()
    {
        CasinoSave.EnsureLoaded();
        if (game.CanStartHand && !animQueued)
        {
            human.chips = CasinoSave.Money;
            lastSyncedMoney = human.chips;
        }
    }

    private void SaveHumanChipsIfChanged()
    {
        if (human.chips == lastSyncedMoney) return;
        lastSyncedMoney = human.chips;
        CasinoSave.SetMoney(human.chips);
    }

    void Update()
    {
        humanActionPauseTimer = Mathf.Max(0f, humanActionPauseTimer - Time.deltaTime);
        if (selector != null && selector.showSelection) { wasHidden = true; return; }
        if (wasHidden) { wasHidden = false; selectedForDiscard.Clear(); SyncHumanFromSave(); }

        // Nowo odrzucone karty (swoje i botów) od razu lecą na kupkę zrzutu obok talii
        if (lastDeckRect.width > 1f && game.muckCards.Count > muckSeen)
        {
            var fresh = game.muckCards.GetRange(muckSeen, game.muckCards.Count - muckSeen);
            muckSeen = game.muckCards.Count;
            CardDisplayGUI.RegisterCardFlight(fresh, CardDisplayGUI.MuckRect(lastDeckRect), lastDeckRect);
        }

        // Faza 1: wszystkie karty ze stołu i zrzutu wracają naraz do głównej talii
        if (returnTimer > 0f)
        {
            returnTimer = Mathf.Max(0f, returnTimer - Time.deltaTime);
            if (returnTimer <= 0f) shuffleTimer = CardDisplayGUI.ShuffleDuration;
            return;
        }

        // Faza 2: tasowanie talii przed rozdaniem nowych kart
        if (shuffleTimer > 0f)
        {
            shuffleTimer = Mathf.Max(0f, shuffleTimer - Time.deltaTime);
            game.ShuffleProgress = shuffleTimer > 0f ? 1f - shuffleTimer / CardDisplayGUI.ShuffleDuration : 0f;
            if (shuffleTimer <= 0f && pendingStart)
            {
                pendingStart = false;
                DealNewHand();
            }
            return;
        }

        game.Tick(Time.deltaTime);
        SaveHumanChipsIfChanged();
        ReadKeys();
    }

    void OnGUI()
    {
        if (selector != null && selector.showSelection) return;

        CasinoVisualsGUI.GetScreenRegions(out Rect topBar, out Rect tableRect, out Rect bottomBar, out float s);
        string info = game.pot > 0 ? $"Pula: {game.pot}$   Stawka: {game.currentBet}$" : $"Portfel: {human.chips}$   Stawka: {game.bigBlind}$";
        CasinoVisualsGUI.DrawTopBar(topBar, "pk_exit", CanExit, game.CanStartHand && !animQueued,
            ExitGame, info, showTemporaryLuckToggle);

        DrawPokerTable(tableRect, s);
        DrawBottomActionBar(bottomBar, s);
    }

    private void DrawPokerTable(Rect table, float s)
    {
        CardDisplayGUI.DrawTableBackground(table);

        // Środek górnej strefy (0.37..0.63) mieści wachlarz zrzutu po lewej i talię główną po prawej
        float deckW = Mathf.Clamp(table.width * 0.062f, 30f * s, 50f * s), deckH = deckW * 1.42f;
        Rect deckRect = new Rect(table.center.x + deckW * 0.42f, table.y + table.height * 0.22f - deckH * 0.5f, deckW, deckH);
        lastDeckRect = deckRect;

        bool canDeal = game.CanStartHand && !animQueued && human.chips > 0 && game.players.Count(p => p.chips > 0) >= 2;
        bool canDraw = game.WaitingForDiscard(human) && selectedForDiscard.Count > 0;
        if (CardDisplayGUI.DrawDeckStack(deckRect, cardArt, 3, humanActionPauseTimer <= 0f && (canDeal || canDraw), canDraw ? CasinoPalette.SeaTeal : (Color?)null))
        {
            if (canDeal) StartNewHand();
            else if (canDraw) ApplyHumanDiscard();
        }

        // Wachlarzyk odrzuconych kart obok talii - rośnie w miarę jak odrzucone karty dolatują
        if (!HideTableCards)
        {
            landedMuckCards.Clear();
            foreach (var c in game.muckCards)
                if (!CardDisplayGUI.IsCardReturning(c)) landedMuckCards.Add(c);
            CardDisplayGUI.DrawMuckPile(deckRect, landedMuckCards, cardArt);
        }

        if (game.ShuffleProgress > 0f)
            CardDisplayGUI.DrawShuffleAnimation(deckRect, cardArt, game.ShuffleProgress);

        DrawPokerSeat(new Rect(table.x + table.width * 0.02f, table.y + table.height * 0.04f, table.width * 0.35f, table.height * 0.41f), ai1, deckRect, s);
        DrawPokerSeat(new Rect(table.x + table.width * 0.63f, table.y + table.height * 0.04f, table.width * 0.35f, table.height * 0.41f), ai2, deckRect, s);
        DrawTableCenter(new Rect(table.x + table.width * 0.20f, table.y + table.height * 0.465f, table.width * 0.60f, table.height * 0.085f), s);
        DrawPokerSeat(new Rect(table.x + table.width * 0.17f, table.y + table.height * 0.56f, table.width * 0.66f, table.height * 0.40f), human, deckRect, s);

        // Karty w locie (do zrzutu albo powrotu do talii) rysujemy na wierzchu stołu
        CardDisplayGUI.DrawReturningCards(cardArt);
    }

    private bool HideTableCards => animQueued && game.phase == PokerPhase.Finished;

    private void DrawTableCenter(Rect centerRect, float s)
    {
        float stepW = Mathf.Min(210f * s, centerRect.width * 0.55f);
        float stepH = Mathf.Min(24f * s, centerRect.height);
        float potW = Mathf.Min(110f * s, centerRect.width * 0.35f);
        float gap = 10f * s;
        bool showPot = game.pot > 0;
        float startX = centerRect.center.x - (showPot ? stepW + potW + gap : stepW) * 0.5f;
        float y = centerRect.center.y - stepH * 0.5f;

        if (game.phase != PokerPhase.Idle)
        {
            int step = game.phase is PokerPhase.Dealing or PokerPhase.FirstBetting ? 0
                : game.phase == PokerPhase.Draw ? 1 : game.phase == PokerPhase.SecondBetting ? 2 : 3;
            CasinoVisualsGUI.DrawPhaseSteps(new Rect(startX, y, stepW, stepH), PhaseLabels, step,
                game.phase == PokerPhase.Finished, game.phase == PokerPhase.Draw ? CasinoPalette.SeaTeal : (Color?)null);
        }

        if (showPot)
            CasinoVisualsGUI.DrawPill(new Rect(startX + stepW + gap, y, potW, stepH), $"{game.pot}$",
                new Color(0.10f, 0.22f, 0.14f, 0.90f), new Color(1f, 0.88f, 0.38f), 13);
    }

    private void DrawPokerSeat(Rect seatRect, PokerPlayer player, Rect deckRect, float s)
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

        float headerH = Mathf.Round(22f * s);
        string role = player.isDealer ? " [D]" : player.isSmallBlind ? " [SB]" : player.isBigBlind ? " [BB]" : "";
        CasinoVisualsGUI.DrawSeatHeader(new Rect(seatRect.x + 8f * s, seatRect.y + 4f * s, seatRect.width - 16f * s, headerH),
            player.name + role, nameColor, $"{player.chips}$", new Color(0.75f, 0.95f, 0.78f));

        DrawSeatStatusPill(seatRect, player, isWin, s);
        if (player.hand.Count == 0 || HideTableCards) return;

        bool canSelect = isHuman && humanActionPauseTimer <= 0f && game.WaitingForDiscard(human);
        bool faceDown = !isHuman && game.phase != PokerPhase.Showdown && game.phase != PokerPhase.Finished;
        float pulse = 0.04f + 0.05f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));

        Color tint = player.folded ? new Color(0.75f, 0.10f, 0.10f, 0.42f)
            : isWin ? new Color(0.95f, 0.85f, 0.25f, 0.10f)
            : isTurn ? (isDrawTurn ? new Color(0.36f, 0.72f, 0.78f, pulse) : new Color(0.25f, 0.85f, 0.35f, pulse))
            : (decisionPhase || game.phase == PokerPhase.Finished) && !isTurn ? new Color(0.08f, 0.08f, 0.08f, 0.45f)
            : Color.clear;

        float topOff = headerH + 8f * s;
        float pillH = Mathf.Round(22f * s);
        float availH = Mathf.Max(26f, seatRect.height - topOff - pillH - 8f * s);
        float cardW = Mathf.Clamp(Mathf.Min((seatRect.width - 24f * s) / 5.4f, availH / 1.42f), 20f, 68f * s);
        float cardH = cardW * 1.42f;
        float startX = seatRect.x + (seatRect.width - (player.hand.Count * cardW + (player.hand.Count - 1) * 4f)) * 0.5f;
        float cardY = seatRect.y + topOff + Mathf.Max(0f, (availH - cardH) * 0.5f);

        for (int i = 0; i < player.hand.Count; i++)
        {
            var cardRect = new Rect(startX + i * (cardW + 4f), cardY, cardW, cardH);
            bool selected = game.phase == PokerPhase.Draw && (isHuman ? selectedForDiscard.Contains(i) : player.cardsToDiscard.Contains(i));
            bool clicked = CardDisplayGUI.DrawCardAt(player.hand[i], cardArt, faceDown, canSelect, selected, cardRect, out bool dragged, dragGroupId, i, tint, deckRect);
            if (clicked && !selectedForDiscard.Remove(i) && selectedForDiscard.Count < 4) selectedForDiscard.Add(i);
            if (dragged && selectedForDiscard.Count < 4) selectedForDiscard.Add(i);
        }
    }

    private void DrawSeatStatusPill(Rect seatRect, PokerPlayer player, bool isWin, float s)
    {
        float pillH = Mathf.Round(20f * s);
        float pillW = Mathf.Min(140f * s, seatRect.width - 16f * s);
        Rect pillRect = new Rect(seatRect.center.x - pillW * 0.5f, seatRect.yMax - pillH - 4f * s, pillW, pillH);

        if (game.phase == PokerPhase.Finished)
        {
            if (isWin && game.lastPayouts.TryGetValue(player, out int winAmt))
            {
                string handName = player.hand.Count == 5 && !player.folded ? $" · {PokerHand.Evaluate(player.hand).Name()}" : "";
                CasinoVisualsGUI.DrawPill(new Rect(seatRect.x + 10f * s, pillRect.y, seatRect.width - 20f * s, pillH),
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

    private void DrawBottomActionBar(Rect bar, float s)
    {
        bool canAct = humanActionPauseTimer <= 0f && !animQueued;
        bool bettingTurn = !game.IsTransitionPending && game.ActivePlayer is HumanPokerPlayer
            && (game.phase == PokerPhase.FirstBetting || game.phase == PokerPhase.SecondBetting);
        int toCall = Mathf.Max(0, game.currentBet - human.currentBet);
        int actualCall = Mathf.Min(toCall, human.chips);

        float gap = Mathf.Round(6f * s);
        float slotW = (bar.width - gap * 3f) / 4f;
        Rect s0 = new Rect(bar.x, bar.y, slotW, bar.height);
        Rect s1 = new Rect(bar.x + (slotW + gap), bar.y, slotW, bar.height);
        Rect s2 = new Rect(bar.x + (slotW + gap) * 2f, bar.y, slotW, bar.height);
        Rect s3 = new Rect(bar.x + (slotW + gap) * 3f, bar.y, slotW, bar.height);

        if (CasinoVisualsGUI.DrawActionButton(s0, "pk_fold", "Pas", "F", canAct && bettingTurn, CasinoPalette.Crimson))
            ApplyHumanAction(-1, toCall);

        string callLabel = bettingTurn && toCall > 0
            ? (actualCall == human.chips ? $"Va Banque {actualCall}$" : $"Wyrównaj {actualCall}$") : "Czekam (0$)";
        if (CasinoVisualsGUI.DrawActionButton(s1, "pk_call", callLabel, "C", canAct && bettingTurn, CasinoPalette.SageGreen))
            ApplyHumanAction(toCall, toCall);

        bool canRaise = bettingTurn && game.CanPlayerRaise(human);
        int maxBet = human.currentBet + human.chips;
        int raiseTo = Mathf.Min(game.MinimumRaiseTo, maxBet);
        string raiseLabel = !bettingTurn ? "Podbij"
            : raiseTo == maxBet ? $"Va Banque {raiseTo}$"
            : game.currentBet == 0 ? $"Postaw {raiseTo}$" : $"Podbij {raiseTo}$";
        if (CasinoVisualsGUI.DrawActionButton(s2, "pk_raise", raiseLabel, "R", canAct && canRaise, CasinoPalette.Brass))
            ApplyHumanAction(raiseTo, toCall);

        if (game.CanStartHand)
        {
            bool canStart = human.chips > 0 && game.players.Count(p => p.chips > 0) >= 2;
            if (CasinoVisualsGUI.DrawActionButton(s3, "pk_draw_start", game.phase == PokerPhase.Finished ? "Nowa ręka" : "Rozdaj",
                "Spacja", canAct && canStart, CasinoPalette.SageGreen))
                StartNewHand();
        }
        else
        {
            string drawLabel = selectedForDiscard.Count == 0 ? "✓ Bez wymiany" : $"↻ Wymień ({selectedForDiscard.Count}/4)";
            if (CasinoVisualsGUI.DrawActionButton(s3, "pk_draw_start", drawLabel, "D", canAct && game.WaitingForDiscard(human), CasinoPalette.SeaTeal))
                ApplyHumanDiscard();
        }
    }

    private void StartNewHand()
    {
        if (!game.CanStartHand || animQueued) return;
        SyncHumanFromSave();
        if (human.chips <= 0 || game.players.Count(p => p.chips > 0) < 2) return;
        selectedForDiscard.Clear();

        if (game.phase == PokerPhase.Finished)
        {
            animQueued = true;
            pendingStart = true;
            var allCards = new List<Card>();
            foreach (var p in game.players) allCards.AddRange(p.hand);
            allCards.AddRange(game.muckCards);
            Rect deckRect = lastDeckRect.width > 1f ? lastDeckRect
                : new Rect(Screen.width * 0.5f, Screen.height * 0.22f - 30f, 44f, 62f);
            CardDisplayGUI.RegisterCardFlight(allCards, deckRect, CardDisplayGUI.MuckRect(deckRect));
            returnTimer = CardDisplayGUI.CardReturnDuration;
            game.ShuffleProgress = 0f;
            return;
        }

        DealNewHand();
    }

    private void DealNewHand()
    {
        SyncHumanFromSave();
        muckSeen = 0;
        landedMuckCards.Clear();
        animQueued = false;
        game.StartNewHand();
        SaveHumanChipsIfChanged();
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
        SaveHumanChipsIfChanged();
        humanActionPauseTimer = CasinoGameTiming.ActionPause;
    }

    private void ReadKeys()
    {
        var k = Keyboard.current;
        if (k == null || humanActionPauseTimer > 0f || animQueued) return;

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
