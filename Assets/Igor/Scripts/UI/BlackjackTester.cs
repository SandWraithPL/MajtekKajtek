using System;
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
    private readonly Wallet wallet = new Wallet(1000);
    private readonly HumanPlayer human = new HumanPlayer { name = "Kajtek" };
    private readonly StatisticalPlayer careful = new StatisticalPlayer { name = "Statystyk" };
    private readonly RiskyPlayer risky = new RiskyPlayer { name = "Ryzykant" };

    private int pendingBet = 10;
    private bool settled;
    private float playerActionPauseTimer;
    private GUIStyle headerStyle;

    public void OpenGame() => enabled = true;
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
        game.actionDelay = actionDelay;
        game.players.Add(human);
        game.players.Add(careful);
        game.players.Add(risky);
    }

    void Update()
    {
        playerActionPauseTimer = Mathf.Max(0f, playerActionPauseTimer - Time.deltaTime);
        if (selector != null && selector.showSelection) return;

        game.Tick(Time.deltaTime);

        // Gdy runda się skończyła, raz wypłacamy wygraną do portfela
        if (game.phase == GamePhase.Finished && !settled)
        {
            settled = true;
            if (human.insuranceBet > 0) wallet.Win(game.GetInsurancePayout(human));
            foreach (var hand in human.hands) wallet.Win(Returned(hand));
        }

        ReadKeys();
    }

    void OnGUI()
    {
        if (selector != null && selector.showSelection) return;
        if (headerStyle == null)
        {
            headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            headerStyle.normal.textColor = CasinoPalette.Parchment;
        }

        float panelW = Mathf.Max(1f, Screen.width - 24f);
        float panelH = Mathf.Max(1f, Screen.height - 26f);
        GUILayout.BeginArea(new Rect(12f, 14f, panelW, panelH));

        DrawTopBar();
        GUILayout.Space(6f);
        DrawBlackjackTable(panelW, Mathf.Max(260f, panelH - 96f));
        GUILayout.Space(8f);
        DrawBottomActionBar();

        GUILayout.EndArea();
    }

    private void DrawTopBar()
    {
        GUILayout.BeginHorizontal(GUILayout.Height(32f));
        if (CanExit && CasinoVisualsGUI.DrawActionSlot("bj_exit", "←", null, game.CanStartRound, CasinoPalette.Brass, 44f, 30f))
            ExitGame();

        GUILayout.FlexibleSpace();
        GUILayout.Label($"Portfel: {wallet.Money}$", headerStyle, GUILayout.Height(30f));
        GUILayout.FlexibleSpace();

        if (showTemporaryLuckToggle) CasinoLuckBoostGUI.DrawToggleInline();
        GUILayout.EndHorizontal();
    }

    private void DrawBlackjackTable(float panelW, float tableH)
    {
        Rect table = GUILayoutUtility.GetRect(panelW, tableH, GUILayout.ExpandWidth(true), GUILayout.Height(tableH));
        CardDisplayGUI.DrawTableBackground(table);

        // Talia obok krupiera - jak jest aktywna, to kliknięcie rozdaje nową rundę lub dobiera kartę
        float deckW = Mathf.Clamp(table.width * 0.068f, 32f, 48f), deckH = deckW * 1.42f;
        Rect deckRect = new Rect(table.x + table.width * 0.76f, table.y + table.height * 0.185f - deckH * 0.5f, deckW, deckH);
        ClampBetToWallet();

        bool canDeal = game.CanStartRound && wallet.Money >= pendingBet && pendingBet > 0;
        bool canHit = game.ActivePlayer is HumanPlayer && game.ActiveHand != null;
        if (CardDisplayGUI.DrawDeckStack(deckRect, cardArt, 3, playerActionPauseTimer <= 0f && (canDeal || canHit)))
        {
            if (canDeal) TryStartRound();
            else if (canHit) { game.Hit(human, game.ActiveHand); playerActionPauseTimer = actionDelay; }
        }

        DrawDealerSeat(new Rect(table.x + table.width * 0.22f, table.y + table.height * 0.035f, table.width * 0.48f, table.height * 0.30f), deckRect);

        BlackjackPlayer[] seats = { careful, human, risky };
        float gap = table.width * 0.025f;
        float seatW = (table.width - gap * 4f) / seats.Length;
        for (int i = 0; i < seats.Length; i++)
            DrawPlayerSeat(new Rect(table.x + gap + i * (seatW + gap), table.y + table.height * 0.365f, seatW, table.height * 0.60f), seats[i], deckRect);
    }

    private void DrawDealerSeat(Rect seatRect, Rect deckRect)
    {
        bool active = game.phase == GamePhase.DealerTurn;
        bool dimmed = game.phase == GamePhase.Insurance || game.phase == GamePhase.PlayerTurns;
        bool neg = game.phase == GamePhase.Finished && game.dealerBust;

        CasinoVisualsGUI.DrawSeatFrame(seatRect, game.dealerHand, active, false, dimmed,
            game.phase == GamePhase.Finished && game.dealerHasBlackjack, neg);

        string score = game.dealerHand.Count == 0 ? ""
            : game.IsDealerOpen ? (game.dealerBust ? "BUST" : game.dealerHasBlackjack ? "BJ" : game.DealerTotal.ToString())
            : $"{game.DealerUpcardValue()}+?";

        CasinoVisualsGUI.DrawSeatHeader(new Rect(seatRect.x + 8f, seatRect.y + 4f, seatRect.width - 16f, 22f),
            "KRUPIER", active ? new Color(1f, 0.90f, 0.45f) : CasinoPalette.Parchment,
            score, neg ? new Color(1f, 0.55f, 0.55f) : new Color(0.85f, 0.95f, 0.85f));

        if (game.dealerHand.Count == 0) return;

        float availH = seatRect.height - 34f;
        float cardW = Mathf.Clamp(Mathf.Min((seatRect.width - 24f) / Mathf.Max(2, game.dealerHand.Count) - 3f, availH / 1.42f), 24f, 54f);
        float cardH = cardW * 1.42f;
        float startX = seatRect.x + (seatRect.width - (game.dealerHand.Count * cardW + (game.dealerHand.Count - 1) * 4f)) * 0.5f;
        float cardY = seatRect.y + 28f + Mathf.Max(0f, (availH - cardH) * 0.5f);

        Color tint = neg ? new Color(0.75f, 0.12f, 0.12f, 0.34f) : dimmed ? new Color(0.08f, 0.08f, 0.08f, 0.44f) : Color.clear;
        for (int i = 0; i < game.dealerHand.Count; i++)
        {
            var cardRect = new Rect(startX + i * (cardW + 4f), cardY, cardW, cardH);
            CardDisplayGUI.DrawCardAt(game.dealerHand[i], cardArt, i == 1 && !game.IsDealerOpen, false, false, cardRect, out _, 0, -1, tint, deckRect);
        }
    }

    private void DrawPlayerSeat(Rect seatRect, BlackjackPlayer player, Rect deckRect)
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

        CasinoVisualsGUI.DrawSeatHeader(new Rect(seatRect.x + 8f, seatRect.y + 4f, seatRect.width - 16f, 22f),
            player.name, isActive ? (isHuman ? new Color(0.55f, 1f, 0.65f) : new Color(1f, 0.90f, 0.45f)) : CasinoPalette.Parchment,
            player.insuranceBet > 0 ? $"🛡 {player.insuranceBet}$" : "", new Color(0.65f, 0.88f, 1f));

        if (player.hands.Count == 0) return;

        int maxCards = 2;
        foreach (var h in player.hands) maxCards = Mathf.Max(maxCards, h.cards.Count);

        float rowH = (seatRect.height - 32f) / Mathf.Max(1, player.hands.Count);
        float availH = Mathf.Max(28f, rowH - 26f);
        float cardW = Mathf.Clamp(Mathf.Min((seatRect.width - 18f - (maxCards - 1) * 3f) / maxCards, availH / 1.42f), 20f, 52f);
        float cardH = cardW * 1.42f;

        for (int i = 0; i < player.hands.Count; i++)
        {
            var hand = player.hands[i];
            float rowY = seatRect.y + 28f + i * rowH;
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

            DrawHandPill(new Rect(seatRect.x + 8f, rowY + cardH + 3f, seatRect.width - 16f, 20f), player, hand);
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

    private void DrawBottomActionBar()
    {
        ClampBetToWallet();
        bool canAct = playerActionPauseTimer <= 0f;
        bool canBet = canAct && game.CanStartRound;
        bool waitIns = game.WaitingForInsurance(human);
        var activeHand = game.ActiveHand;
        bool humanTurn = !waitIns && game.ActivePlayer is HumanPlayer && activeHand != null;

        GUILayout.BeginHorizontal(GUILayout.Height(42f));

        if (CasinoVisualsGUI.DrawActionSlot("bj_bet_minus", "−", null, canBet && pendingBet > 10, CasinoPalette.Brass, 38f, 40f))
            pendingBet = Mathf.Max(10, pendingBet - 10);
        GUILayout.Label($"{pendingBet}$", headerStyle, GUILayout.Width(52f), GUILayout.Height(40f));
        if (CasinoVisualsGUI.DrawActionSlot("bj_bet_plus", "+", null, canBet && pendingBet + 10 <= wallet.Money, CasinoPalette.Brass, 38f, 40f))
            pendingBet += 10;

        GUILayout.Space(6f);

        if (waitIns)
        {
            int cost = human.hands.Count > 0 ? human.hands[0].bet / 2 : 0;
            if (CasinoVisualsGUI.DrawActionSlot("bj_primary", $"🛡 Ubezpiecz {cost}$", "A", canAct && wallet.Money >= cost, CasinoPalette.Brass, 0f, 40f))
                TryInsurance(true, cost);
            if (CasinoVisualsGUI.DrawActionSlot("bj_stand", "Pomiń", "S", canAct, CasinoPalette.Brass, 0f, 40f))
                TryInsurance(false, cost);
            CasinoVisualsGUI.DrawActionSlot("bj_double", "Podwój", "D", false, CasinoPalette.Brass, 0f, 40f);
            CasinoVisualsGUI.DrawActionSlot("bj_split", "Rozdziel", "F", false, CasinoPalette.Brass, 0f, 40f);
        }
        else
        {
            bool canStart = game.CanStartRound && wallet.Money >= pendingBet && pendingBet > 0;
            string primaryLabel = game.CanStartRound ? (game.phase == GamePhase.Finished ? "Nowa runda" : "Rozdaj") : "Dobierz";
            if (CasinoVisualsGUI.DrawActionSlot("bj_primary", primaryLabel, game.CanStartRound ? "Spacja" : "A",
                canAct && (game.CanStartRound ? canStart : humanTurn), CasinoPalette.SageGreen, 0f, 40f))
            {
                if (game.CanStartRound) TryStartRound();
                else if (humanTurn) { game.Hit(human, activeHand); playerActionPauseTimer = actionDelay; }
            }

            if (CasinoVisualsGUI.DrawActionSlot("bj_stand", "Zostań", "S", canAct && humanTurn, CasinoPalette.Brass, 0f, 40f))
            {
                game.Stand(human, activeHand);
                playerActionPauseTimer = actionDelay;
            }

            bool canDouble = humanTurn && activeHand.cards.Count == 2 && !activeHand.doubled && wallet.Money >= activeHand.bet;
            if (CasinoVisualsGUI.DrawActionSlot("bj_double", "Podwój", "D", canAct && canDouble, CasinoPalette.Brass, 0f, 40f))
                TryExtraBet(activeHand, true);

            bool canSplit = humanTurn && game.CanSplit(human, activeHand) && wallet.Money >= activeHand.bet;
            if (CasinoVisualsGUI.DrawActionSlot("bj_split", "Rozdziel", "F", canAct && canSplit, CasinoPalette.Brass, 0f, 40f))
                TryExtraBet(activeHand, false);
        }

        GUILayout.EndHorizontal();
    }

    private void ClampBetToWallet()
    {
        if (wallet.Money >= 10 && pendingBet > wallet.Money)
            pendingBet = Mathf.Max(10, (wallet.Money / 10) * 10);
    }

    private void TryStartRound()
    {
        if (!game.CanStartRound || pendingBet <= 0 || !wallet.TryBet(pendingBet)) return;
        settled = false;
        game.StartNewRound();
        foreach (var p in game.players) game.PlaceBet(p.hands[0], pendingBet);
        playerActionPauseTimer = actionDelay;
    }

    private void TryExtraBet(BlackjackHand hand, bool isDouble)
    {
        int extra = hand.bet;
        if (wallet.Money < extra) return;
        bool ok = isDouble ? game.DoubleDown(human, hand) : game.Split(human, hand);
        if (ok) { wallet.TryBet(extra); playerActionPauseTimer = actionDelay; }
    }

    private void TryInsurance(bool take, int cost)
    {
        if (take && wallet.Money < cost) return;
        if (game.TakeInsurance(human, take) && take && cost > 0) wallet.TryBet(cost);
        playerActionPauseTimer = actionDelay;
    }

    private int Returned(BlackjackHand hand) => (int)(hand.bet * game.GetHandPayout(hand));

    private void ReadKeys()
    {
        var k = Keyboard.current;
        if (k == null || playerActionPauseTimer > 0f) return;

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
