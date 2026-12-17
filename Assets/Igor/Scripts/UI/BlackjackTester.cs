using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Obsługa stołu Blackjacka: rysowanie stołu, talii, kart, animacji i klikania/klawiatury
public class BlackjackTester : MonoBehaviour
{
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

    [SerializeField] private float actionDelay = CasinoGameTiming.ActionPause;

    private readonly BlackjackGame game = new BlackjackGame();
    private readonly HumanPlayer human = new HumanPlayer { name = "Kajtek" };
    private readonly StatisticalPlayer careful = new StatisticalPlayer { name = "Statystyk" };
    private readonly RiskyPlayer risky = new RiskyPlayer { name = "Ryzykant" };

    private int pendingBet = 10;
    private bool settled;
    private float playerActionPauseTimer;
    private float returnTimer;
    private float shuffleTimer;
    private bool animQueued;
    private Rect lastDeckRect;
    private bool pendingStart;
    private GUIStyle betLabelStyle;

    // Wspólny portfel Kajtka ze zapisem stanu
    private Wallet Wallet => CasinoSave.Wallet;

    public void OpenGame()
    {
        CasinoSave.EnsureLoaded();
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
        CasinoSave.EnsureLoaded();
        game.actionDelay = actionDelay;
        game.players.Add(human);
        game.players.Add(careful);
        game.players.Add(risky);
    }

    void OnEnable() => CasinoSave.EnsureLoaded();

    void Update()
    {
        playerActionPauseTimer = Mathf.Max(0f, playerActionPauseTimer - Time.deltaTime);
        if (selector != null && selector.showSelection) return;

        // Faza 1: wszystkie karty wracają naraz ze stołu do głównej talii
        if (returnTimer > 0f)
        {
            returnTimer = Mathf.Max(0f, returnTimer - Time.deltaTime);
            if (returnTimer <= 0f) shuffleTimer = CardDisplayGUI.ShuffleDuration;
            return;
        }

        // Faza 2: krótkie tasowanie talii przed rozdaniem nowych kart
        if (shuffleTimer > 0f)
        {
            shuffleTimer = Mathf.Max(0f, shuffleTimer - Time.deltaTime);
            game.ShuffleProgress = shuffleTimer > 0f ? 1f - shuffleTimer / CardDisplayGUI.ShuffleDuration : 0f;
            if (shuffleTimer <= 0f && pendingStart)
            {
                pendingStart = false;
                DealRound();
            }
            return;
        }

        game.Tick(Time.deltaTime);

        if (game.phase == GamePhase.Finished && !settled)
        {
            settled = true;
            if (human.insuranceBet > 0) Wallet.Win(game.GetInsurancePayout(human));
            foreach (var hand in human.hands) Wallet.Win(Returned(hand));
            CasinoSave.Save();
        }

        ReadKeys();
    }

    void OnGUI()
    {
        if (selector != null && selector.showSelection) return;

        CasinoVisualsGUI.GetScreenRegions(out Rect topBar, out Rect tableRect, out Rect bottomBar, out float s);
        CasinoVisualsGUI.DrawTopBar(topBar, "bj_exit", CanExit, game.CanStartRound && !animQueued,
            ExitGame, $"Portfel: {Wallet.Money}$", showTemporaryLuckToggle);

        DrawBlackjackTable(tableRect, s);
        DrawBottomActionBar(bottomBar, s);
    }

    private void DrawBlackjackTable(Rect table, float s)
    {
        CardDisplayGUI.DrawTableBackground(table);

        float deckW = Mathf.Clamp(table.width * 0.068f, 32f * s, 54f * s), deckH = deckW * 1.42f;
        Rect deckRect = new Rect(table.x + table.width * 0.76f, table.y + table.height * 0.185f - deckH * 0.5f, deckW, deckH);
        lastDeckRect = deckRect;
        ClampBetToWallet();

        // Talia na stole + lecące karty powrotne + animacja tasowania
        bool canDeal = game.CanStartRound && !animQueued && Wallet.Money >= pendingBet && pendingBet > 0;
        bool canHit = game.ActivePlayer is HumanPlayer && game.ActiveHand != null;
        if (CardDisplayGUI.DrawDeckStack(deckRect, cardArt, 3, playerActionPauseTimer <= 0f && (canDeal || canHit)))
        {
            if (canDeal) TryStartRound();
            else if (canHit) { game.Hit(human, game.ActiveHand); playerActionPauseTimer = actionDelay; }
        }

        if (game.ShuffleProgress > 0f)
            CardDisplayGUI.DrawShuffleAnimation(deckRect, cardArt, game.ShuffleProgress);

        DrawDealerSeat(new Rect(table.x + table.width * 0.22f, table.y + table.height * 0.035f, table.width * 0.48f, table.height * 0.30f), deckRect, s);

        BlackjackPlayer[] seats = { careful, human, risky };
        float gap = table.width * 0.025f;
        float seatW = (table.width - gap * 4f) / seats.Length;
        for (int i = 0; i < seats.Length; i++)
            DrawPlayerSeat(new Rect(table.x + gap + i * (seatW + gap), table.y + table.height * 0.365f, seatW, table.height * 0.60f), seats[i], deckRect, s);

        // Karty wracające do talii rysujemy na wierzchu stołu żeby płynnie wleciały na talię
        CardDisplayGUI.DrawReturningCards(cardArt);
    }

    private bool HideTableCards => animQueued && game.phase == GamePhase.Finished;

    private void DrawDealerSeat(Rect seatRect, Rect deckRect, float s)
    {
        bool active = game.phase == GamePhase.DealerTurn;
        bool dimmed = game.phase == GamePhase.Insurance || game.phase == GamePhase.PlayerTurns;
        bool neg = game.phase == GamePhase.Finished && game.dealerBust;

        CasinoVisualsGUI.DrawSeatFrame(seatRect, game.dealerHand, active, false, dimmed,
            game.phase == GamePhase.Finished && game.dealerHasBlackjack, neg);

        string score = game.dealerHand.Count == 0 ? ""
            : game.IsDealerOpen ? (game.dealerBust ? "BUST" : game.dealerHasBlackjack ? "BJ" : game.DealerTotal.ToString())
            : $"{game.DealerUpcardValue()}+?";

        float headerH = Mathf.Round(22f * s);
        CasinoVisualsGUI.DrawSeatHeader(new Rect(seatRect.x + 8f * s, seatRect.y + 4f * s, seatRect.width - 16f * s, headerH),
            "KRUPIER", active ? new Color(1f, 0.90f, 0.45f) : CasinoPalette.Parchment,
            score, neg ? new Color(1f, 0.55f, 0.55f) : new Color(0.85f, 0.95f, 0.85f));

        if (game.dealerHand.Count == 0 || HideTableCards) return;

        float topOff = headerH + 8f * s;
        float availH = Mathf.Max(24f, seatRect.height - topOff - 6f * s);
        float cardW = Mathf.Clamp(Mathf.Min((seatRect.width - 24f * s) / Mathf.Max(2, game.dealerHand.Count) - 3f, availH / 1.42f), 22f, 60f * s);
        float cardH = cardW * 1.42f;
        float startX = seatRect.x + (seatRect.width - (game.dealerHand.Count * cardW + (game.dealerHand.Count - 1) * 4f)) * 0.5f;
        float cardY = seatRect.y + topOff + Mathf.Max(0f, (availH - cardH) * 0.5f);

        Color tint = neg ? new Color(0.75f, 0.12f, 0.12f, 0.34f) : dimmed ? new Color(0.08f, 0.08f, 0.08f, 0.44f) : Color.clear;
        for (int i = 0; i < game.dealerHand.Count; i++)
        {
            var cardRect = new Rect(startX + i * (cardW + 4f), cardY, cardW, cardH);
            CardDisplayGUI.DrawCardAt(game.dealerHand[i], cardArt, i == 1 && !game.IsDealerOpen, false, false, cardRect, out _, 0, -1, tint, deckRect);
        }
    }

    private void DrawPlayerSeat(Rect seatRect, BlackjackPlayer player, Rect deckRect, float s)
    {
        bool isHuman = player is HumanPlayer;
        bool insuranceWait = game.WaitingForInsurance(player);
        bool isActive = game.ActivePlayer == player || insuranceWait;
        bool inTurns = game.phase == GamePhase.Insurance || game.phase == GamePhase.PlayerTurns || game.phase == GamePhase.DealerTurn;
        bool allBust = player.hands.Count > 0 && player.hands.TrueForAll(h => h.bust);
        bool anyWin = game.phase == GamePhase.Finished && player.hands.Exists(h => game.GetHandPayout(h) > 1f);
        bool allLose = game.phase == GamePhase.Finished && player.hands.TrueForAll(h => game.GetHandPayout(h) == 0f);

        CasinoVisualsGUI.DrawSeatFrame(seatRect, player, isActive, isHuman,
            (inTurns && !isActive) || (game.phase == GamePhase.Finished && allLose && !allBust), anyWin, allBust || allLose);

        float headerH = Mathf.Round(22f * s);
        CasinoVisualsGUI.DrawSeatHeader(new Rect(seatRect.x + 8f * s, seatRect.y + 4f * s, seatRect.width - 16f * s, headerH),
            player.name, isActive ? (isHuman ? new Color(0.55f, 1f, 0.65f) : new Color(1f, 0.90f, 0.45f)) : CasinoPalette.Parchment,
            player.insuranceBet > 0 ? $"🛡 {player.insuranceBet}$" : "", new Color(0.65f, 0.88f, 1f));

        if (player.hands.Count == 0 || HideTableCards) return;

        int maxCards = 2;
        foreach (var h in player.hands) maxCards = Mathf.Max(maxCards, h.cards.Count);

        float topOff = headerH + 8f * s;
        float pillH = Mathf.Round(20f * s);
        float rowH = (seatRect.height - topOff - 4f * s) / Mathf.Max(1, player.hands.Count);
        float availH = Mathf.Max(24f, rowH - pillH - 6f * s);
        float cardW = Mathf.Clamp(Mathf.Min((seatRect.width - 18f * s - (maxCards - 1) * 3f) / maxCards, availH / 1.42f), 20f, 58f * s);
        float cardH = cardW * 1.42f;

        for (int i = 0; i < player.hands.Count; i++)
        {
            var hand = player.hands[i];
            float rowY = seatRect.y + topOff + i * rowH;
            bool handActive = isActive && (insuranceWait || game.ActiveHand == hand);
            float pulse = 0.04f + 0.05f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));
            float payout = game.phase == GamePhase.Finished ? game.GetHandPayout(hand) : -1f;

            Color tint = hand.bust ? new Color(0.78f, 0.10f, 0.10f, 0.38f)
                : handActive ? new Color(0.25f, 0.85f, 0.35f, pulse)
                : (game.phase == GamePhase.Finished && payout == 0f) ? new Color(0.65f, 0.12f, 0.12f, 0.30f)
                : (hand.stand || (inTurns && !handActive)) ? new Color(0.08f, 0.08f, 0.08f, 0.45f)
                : Color.clear;

            float startX = seatRect.x + (seatRect.width - (hand.cards.Count * cardW + Mathf.Max(0, hand.cards.Count - 1) * 3f)) * 0.5f;
            for (int c = 0; c < hand.cards.Count; c++)
                CardDisplayGUI.DrawCardAt(hand.cards[c], cardArt, false, false, false,
                    new Rect(startX + c * (cardW + 3f), rowY, cardW, cardH), out _, 0, -1, tint, deckRect);

            DrawHandPill(new Rect(seatRect.x + 8f * s, rowY + cardH + 3f * s, seatRect.width - 16f * s, pillH), player, hand);
        }
    }

    private void DrawHandPill(Rect rect, BlackjackPlayer player, BlackjackHand hand)
    {
        if (hand.cards.Count == 0) return;
        string score = hand.bust ? "BUST" : hand.IsBlackjack() ? "BJ" : hand.Calculate().ToString();

        if (game.phase == GamePhase.Finished)
        {
            float mult = game.GetHandPayout(hand);
            int net = Returned(hand) - hand.bet;
            string suffix = player is HumanPlayer ? (net > 0 ? $" · +{net}$" : net < 0 ? $" · {net}$" : " · =") : (mult > 1f ? " · ✓" : mult == 1f ? " · =" : " · ✕");
            Color bg = mult > 1f ? new Color(0.18f, 0.54f, 0.24f, 0.94f) : mult == 1f ? new Color(0.48f, 0.42f, 0.12f, 0.90f) : new Color(0.55f, 0.14f, 0.14f, 0.90f);
            CasinoVisualsGUI.DrawPill(rect, score + suffix, bg, mult > 1f ? new Color(1f, 0.96f, 0.65f) : Color.white, 11);
            return;
        }

        string betTag = hand.bet > 0 ? $" · {hand.bet}$" : "";
        CasinoVisualsGUI.DrawPill(rect, score + betTag, hand.bust ? new Color(0.55f, 0.14f, 0.14f, 0.90f) : new Color(0.10f, 0.20f, 0.15f, 0.88f), Color.white, 11);
    }

    private void DrawBottomActionBar(Rect bar, float s)
    {
        ClampBetToWallet();
        bool canAct = playerActionPauseTimer <= 0f && !animQueued;
        bool canBet = canAct && game.CanStartRound;
        bool waitIns = game.WaitingForInsurance(human);
        var activeHand = game.ActiveHand;
        bool humanTurn = !waitIns && game.ActivePlayer is HumanPlayer && activeHand != null;

        if (betLabelStyle == null)
        {
            betLabelStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
            betLabelStyle.normal.textColor = CasinoPalette.Parchment;
        }
        betLabelStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(16f * s), 12, 22);

        float gap = Mathf.Round(6f * s);
        float betBtnW = Mathf.Round(38f * s);
        float betValW = Mathf.Round(60f * s);
        float x = bar.x;

        if (CasinoVisualsGUI.DrawActionButton(new Rect(x, bar.y, betBtnW, bar.height), "bj_bet_minus", "-", null, canBet && pendingBet > 10, CasinoPalette.Brass))
            pendingBet = Mathf.Max(10, pendingBet - 10);
        x += betBtnW + gap * 0.5f;

        GUI.Label(new Rect(x, bar.y, betValW, bar.height), $"{pendingBet}$", betLabelStyle);
        x += betValW + gap * 0.5f;

        if (CasinoVisualsGUI.DrawActionButton(new Rect(x, bar.y, betBtnW, bar.height), "bj_bet_plus", "+", null, canBet && pendingBet + 10 <= Wallet.Money, CasinoPalette.Brass))
            pendingBet += 10;
        x += betBtnW + gap * 1.5f;

        float remW = Mathf.Max(100f, bar.xMax - x);
        float slotW = (remW - gap * 3f) / 4f;

        Rect s0 = new Rect(x, bar.y, slotW, bar.height);
        Rect s1 = new Rect(x + (slotW + gap), bar.y, slotW, bar.height);
        Rect s2 = new Rect(x + (slotW + gap) * 2f, bar.y, slotW, bar.height);
        Rect s3 = new Rect(x + (slotW + gap) * 3f, bar.y, slotW, bar.height);

        if (waitIns)
        {
            int cost = human.hands.Count > 0 ? human.hands[0].bet / 2 : 0;
            if (CasinoVisualsGUI.DrawActionButton(s0, "bj_primary", $"🛡 Ubezpiecz {cost}$", "A", canAct && Wallet.Money >= cost, CasinoPalette.Brass))
                TryInsurance(true, cost);
            if (CasinoVisualsGUI.DrawActionButton(s1, "bj_stand", "Pomiń", "S", canAct, CasinoPalette.Brass))
                TryInsurance(false, cost);
            CasinoVisualsGUI.DrawActionButton(s2, "bj_double", "Podwój", "D", false, CasinoPalette.Brass);
            CasinoVisualsGUI.DrawActionButton(s3, "bj_split", "Rozdziel", "F", false, CasinoPalette.Brass);
        }
        else
        {
            bool canStart = game.CanStartRound && Wallet.Money >= pendingBet && pendingBet > 0;
            string primaryLabel = game.CanStartRound ? (game.phase == GamePhase.Finished ? "Nowa runda" : "Rozdaj") : "Dobierz";
            if (CasinoVisualsGUI.DrawActionButton(s0, "bj_primary", primaryLabel, game.CanStartRound ? "Spacja" : "A",
                canAct && (game.CanStartRound ? canStart : humanTurn), CasinoPalette.SageGreen))
            {
                if (game.CanStartRound) TryStartRound();
                else if (humanTurn) { game.Hit(human, activeHand); playerActionPauseTimer = actionDelay; }
            }

            if (CasinoVisualsGUI.DrawActionButton(s1, "bj_stand", "Zostań", "S", canAct && humanTurn, CasinoPalette.Brass))
            {
                game.Stand(human, activeHand);
                playerActionPauseTimer = actionDelay;
            }

            bool canDouble = humanTurn && activeHand.cards.Count == 2 && !activeHand.doubled && Wallet.Money >= activeHand.bet;
            if (CasinoVisualsGUI.DrawActionButton(s2, "bj_double", "Podwój", "D", canAct && canDouble, CasinoPalette.Brass))
                TryExtraBet(activeHand, true);

            bool canSplit = humanTurn && game.CanSplit(human, activeHand) && Wallet.Money >= activeHand.bet;
            if (CasinoVisualsGUI.DrawActionButton(s3, "bj_split", "Rozdziel", "F", canAct && canSplit, CasinoPalette.Brass))
                TryExtraBet(activeHand, false);
        }
    }

    private void ClampBetToWallet()
    {
        if (Wallet.Money >= 10 && pendingBet > Wallet.Money)
            pendingBet = Mathf.Max(10, (Wallet.Money / 10) * 10);
    }

    private void TryStartRound()
    {
        if (!game.CanStartRound || pendingBet <= 0 || Wallet.Money < pendingBet || animQueued) return;

        if (game.phase == GamePhase.Finished)
        {
            animQueued = true;
            pendingStart = true;
            var allCards = new List<Card>(game.dealerHand);
            foreach (var p in game.players) foreach (var h in p.hands) allCards.AddRange(h.cards);
            Rect deckRect = lastDeckRect.width > 1f ? lastDeckRect
                : new Rect(Screen.width * 0.76f, Screen.height * 0.185f - 40f, 40f, 57f);
            CardDisplayGUI.RegisterCardFlight(allCards, deckRect, deckRect);
            returnTimer = CardDisplayGUI.CardReturnDuration;
            game.ShuffleProgress = 0f;
            return;
        }

        DealRound();
    }

    private void DealRound()
    {
        if (!Wallet.TryBet(pendingBet)) return;
        CasinoSave.Save();
        settled = false;
        animQueued = false;
        game.StartNewRound();
        foreach (var p in game.players) game.PlaceBet(p.hands[0], pendingBet);
        playerActionPauseTimer = actionDelay;
    }

    private void TryExtraBet(BlackjackHand hand, bool isDouble)
    {
        int extra = hand.bet;
        if (Wallet.Money < extra) return;
        bool ok = isDouble ? game.DoubleDown(human, hand) : game.Split(human, hand);
        if (ok)
        {
            Wallet.TryBet(extra);
            CasinoSave.Save();
            playerActionPauseTimer = actionDelay;
        }
    }

    private void TryInsurance(bool take, int cost)
    {
        if (take && Wallet.Money < cost) return;
        if (game.TakeInsurance(human, take) && take && cost > 0)
        {
            Wallet.TryBet(cost);
            CasinoSave.Save();
        }
        playerActionPauseTimer = actionDelay;
    }

    private int Returned(BlackjackHand hand) => (int)(hand.bet * game.GetHandPayout(hand));

    private void ReadKeys()
    {
        var k = Keyboard.current;
        if (k == null || playerActionPauseTimer > 0f || animQueued) return;

        if (k.spaceKey.wasPressedThisFrame && game.CanStartRound) { TryStartRound(); return; }
        if (game.WaitingForInsurance(human))
        {
            int cost = human.hands.Count > 0 ? human.hands[0].bet / 2 : 0;
            if (k.aKey.wasPressedThisFrame) TryInsurance(true, cost);
            if (k.sKey.wasPressedThisFrame) TryInsurance(false, cost);
            return;
        }

        var hand = game.ActiveHand;
        if (!(game.ActivePlayer is HumanPlayer) || hand == null) return;
        if (k.aKey.wasPressedThisFrame) { game.Hit(human, hand); playerActionPauseTimer = actionDelay; }
        if (k.sKey.wasPressedThisFrame) { game.Stand(human, hand); playerActionPauseTimer = actionDelay; }
        if (k.dKey.wasPressedThisFrame) TryExtraBet(hand, true);
        if (k.fKey.wasPressedThisFrame) TryExtraBet(hand, false);
    }
}
