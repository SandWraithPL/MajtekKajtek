using UnityEngine;
using UnityEngine.InputSystem;

public class BlackjackTester : MonoBehaviour
{
    [Tooltip("Optional temporary menu reference. Leave empty when a physical table starts the game.")]
    public GameSelector selector;
    public CardArt cardArt;

    [SerializeField] private float actionDelay = CasinoGameTiming.ActionPause;

    private readonly BlackjackGame game = new BlackjackGame();
    private readonly Wallet wallet = new Wallet(1000);
    private readonly HumanPlayer human = new HumanPlayer { name = "Kajtek" };
    private readonly StatisticalPlayer careful = new StatisticalPlayer { name = "Statystyk" };
    private readonly RiskyPlayer risky = new RiskyPlayer { name = "Ryzykant" };

    private int pendingBet = 10;
    private bool settled;
    private string walletLine = "";
    private Vector2 scroll;
    private bool wasHidden = true;
    private float playerActionPauseTimer;

    private GUIStyle labelStyle;
    private GUIStyle headerStyle;
    private GUIStyle winStyle;
    private GUIStyle loseStyle;
    private GUIStyle pushStyle;
    private GUIStyle buttonStyle;
    private GUIStyle smallStyle;

    void Awake()
    {
        game.actionDelay = actionDelay;
        game.players.Add(human);
        game.players.Add(careful);
        game.players.Add(risky);
        scroll = Vector2.zero;
    }

    void Update()
    {
        playerActionPauseTimer = Mathf.Max(0f, playerActionPauseTimer - Time.deltaTime);

        if (selector != null && selector.showSelection)
        {
            wasHidden = true;
            return;
        }

        if (wasHidden)
        {
            wasHidden = false;
            scroll = Vector2.zero;
        }

        game.Tick(Time.deltaTime);

        if (game.phase == GamePhase.Finished && !settled)
        {
            settled = true;
            Settle();
        }

        ReadKeys();
    }

    void OnGUI()
    {
        if (selector != null && selector.showSelection) return;

        EnsureStyles();

        // Górny margines większy, żeby przycisk "Wróć" nie był ucięty
        float marginX = 12f;
        float marginTop = 28f;
        float marginBottom = 12f;
        float panelWidth = Mathf.Max(1f, Screen.width - marginX * 2f);
        float panelHeight = Mathf.Max(1f, Screen.height - marginTop - marginBottom);

        GUILayout.BeginArea(new Rect(marginX, marginTop, panelWidth, panelHeight));
        CasinoLuckBoostGUI.DrawToggle(buttonStyle);

        scroll = GUILayout.BeginScrollView(scroll, false, true,
            GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(false));

        // Przycisk "Wróć" tylko poza rundą (Idle lub Finished)
        if (selector != null && game.CanStartRound)
        {
            if (GUILayout.Button("Wróć do wyboru gry", buttonStyle, GUILayout.Height(34f)))
                selector.ReturnToSelection();
            GUILayout.Space(6f);
        }

        GUILayout.Label($"Portfel: {wallet.Money}$    Zakład: {pendingBet}$", headerStyle);
        GUILayout.Label($"Talia krupiera: {BlackjackGame.DeckCount} talii", smallStyle);
        GUILayout.Label("Status: " + game.PhaseText(), labelStyle);
        if (game.phase == GamePhase.PlayerTurns && game.ActivePlayer != null)
            GUILayout.Label(game.ActivePlayer is HumanPlayer
                ? "TWOJA KOLEJ - wykonaj ruch."
                : $"Ruch: {game.ActivePlayer.name}.", headerStyle);

        if (game.CanStartRound)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-10", buttonStyle, GUILayout.Width(60f), GUILayout.Height(32f)))
                pendingBet = Mathf.Max(10, pendingBet - 10);
            if (GUILayout.Button("+10", buttonStyle, GUILayout.Width(60f), GUILayout.Height(32f)))
                pendingBet += 10;
            GUILayout.EndHorizontal();

            GUI.enabled = wallet.Money >= pendingBet && pendingBet > 0;
            string caption = game.phase == GamePhase.Finished ? "Nowa runda  [Spacja]" : "Rozdaj  [Spacja]";
            if (GUILayout.Button(caption, buttonStyle, GUILayout.Height(36f)))
                TryStartRound();
            GUI.enabled = true;
        }

        GUILayout.Space(10f);
        DrawBlackjackTable(Mathf.Max(1f, panelWidth - 20f));
        DrawPlayerActions();

        GUILayout.Space(10f);

        if (game.WaitingForInsurance(human))
        {
            int cost = human.hands.Count > 0 ? human.hands[0].bet / 2 : 0;
            GUILayout.Label($"Krupier ma asa. Ubezpieczenie: {cost}$", headerStyle);
            if (GUILayout.Button("Biorę ubezpieczenie [A]", buttonStyle, GUILayout.Height(32f)))
                TryInsurance(true, cost);
            if (GUILayout.Button("Nie [S]", buttonStyle, GUILayout.Height(32f)))
                game.TakeInsurance(human, false);
            GUILayout.Space(10f);
        }

        if (game.phase == GamePhase.Finished)
            DrawResults();

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawBlackjackTable(float panelWidth)
    {
        float tableHeight = Mathf.Clamp(Screen.height * 0.58f, 340f, 470f);
        Rect tableRect = GUILayoutUtility.GetRect(panelWidth, tableHeight,
            GUILayout.ExpandWidth(true), GUILayout.Height(tableHeight));
        CardDisplayGUI.DrawTableBackground(tableRect);

        DrawDealerSeat(new Rect(tableRect.x + tableRect.width * 0.28f,
            tableRect.y + tableRect.height * 0.025f, tableRect.width * 0.44f,
            tableRect.height * 0.29f));

        int playerCount = game.players.Count;
        if (playerCount == 0) return;
        float seatWidth = tableRect.width / playerCount * 0.96f;
        float gap = tableRect.width / playerCount * 0.04f;
        for (int i = 0; i < playerCount; i++)
        {
            float x = tableRect.x + gap * 0.5f + i * (seatWidth + gap);
            DrawPlayerSeat(new Rect(x, tableRect.y + tableRect.height * 0.34f,
                seatWidth, tableRect.height * 0.64f), game.players[i]);
        }
    }

    private void DrawDealerSeat(Rect seatRect)
    {
        bool dealerActive = game.phase == GamePhase.DealerTurn;
        GUI.Label(new Rect(seatRect.x, seatRect.y, seatRect.width, 24f),
            dealerActive ? "► KRUPIER - RUCH" : "KRUPIER", headerStyle);
        if (game.dealerHand.Count > 0)
        {
            float cardWidth = Mathf.Min(48f,
                (seatRect.width - 12f - (game.dealerHand.Count - 1) * 3f) / game.dealerHand.Count);
            float cardHeight = cardWidth * 1.42f;
            float rowWidth = game.dealerHand.Count * cardWidth +
                (game.dealerHand.Count - 1) * 3f;
            float startX = seatRect.x + (seatRect.width - rowWidth) * 0.5f;
            for (int i = 0; i < game.dealerHand.Count; i++)
            {
                var cardRect = new Rect(startX + i * (cardWidth + 3f),
                    seatRect.y + 26f, cardWidth, cardHeight);
                bool faceDown = i == 1 && !game.IsDealerOpen;
                bool dealerMustWait = game.phase == GamePhase.Insurance
                    || game.phase == GamePhase.PlayerTurns;
                Color cardTint = dealerMustWait && !dealerActive
                    ? new Color(0.25f, 0.25f, 0.25f, 0.4f)
                    : Color.clear;
                CardDisplayGUI.DrawCardAt(game.dealerHand[i], cardArt, faceDown,
                    false, false, cardRect, out _, 0, -1, cardTint);
            }
        }
        else
            GUI.Label(new Rect(seatRect.x, seatRect.y + 24f, seatRect.width, 20f), "-", labelStyle);

        if (game.IsDealerOpen)
            GUI.Label(new Rect(seatRect.x, seatRect.yMax - 23f, seatRect.width, 20f),
                $"Wynik: {game.DealerTotal}", labelStyle);
    }

    private void DrawPlayerSeat(Rect seatRect, BlackjackPlayer player)
    {
        bool isWaitingForInsurance = game.WaitingForInsurance(player);
        bool isActive = game.ActivePlayer == player || isWaitingForInsurance;
        string role = player is HumanPlayer ? "Ty"
            : player is StatisticalPlayer ? "NPC ostrożny" : "NPC ryzykowny";
        string turnState = game.phase == GamePhase.PlayerTurns
            ? isActive ? (player is HumanPlayer ? " - TWOJA KOLEJ" : " - ruch NPC") : " - czeka"
            : isWaitingForInsurance ? " - DECYZJA" : "";
        string title = isActive ? "► " + player.name + turnState : player.name + turnState;
        GUI.Label(new Rect(seatRect.x, seatRect.y, seatRect.width, 24f),
            $"{title} ({role})", headerStyle);

        int maxCards = 1;
        foreach (var hand in player.hands)
            maxCards = Mathf.Max(maxCards, hand.cards.Count);
        float rowHeight = (seatRect.height - 28f) / Mathf.Max(1, player.hands.Count);
        float cardHeight = Mathf.Clamp(rowHeight - 22f, 32f, 62f);
        float cardWidth = Mathf.Min(cardHeight / 1.42f,
            (seatRect.width - 12f - maxCards * 3f) / maxCards);
        cardWidth = Mathf.Max(18f, cardWidth);
        cardHeight = cardWidth * 1.42f;

        for (int i = 0; i < player.hands.Count; i++)
        {
            var hand = player.hands[i];
            string prefix = player.hands.Count > 1 ? $"[{i + 1}] " : "";
            float rowY = seatRect.y + 27f + i * rowHeight;
            GUI.Label(new Rect(seatRect.x, rowY, seatRect.width, 18f),
                prefix + HandLine(hand), smallStyle);
            float rowWidth = hand.cards.Count * cardWidth +
                Mathf.Max(0, hand.cards.Count - 1) * 3f;
            float startX = seatRect.x + (seatRect.width - rowWidth) * 0.5f;
            for (int cardIndex = 0; cardIndex < hand.cards.Count; cardIndex++)
            {
                var cardRect = new Rect(startX + cardIndex * (cardWidth + 3f),
                    rowY + 18f, cardWidth, cardHeight);
                Color cardTint = hand.bust
                    ? new Color(0.9f, 0.12f, 0.12f, 0.34f)
                    : hand.stand || ((game.phase == GamePhase.Insurance
                        || game.phase == GamePhase.PlayerTurns
                        || game.phase == GamePhase.DealerTurn) && !isActive)
                        ? new Color(0.25f, 0.25f, 0.25f, 0.48f)
                        : Color.clear;
                CardDisplayGUI.DrawCardAt(hand.cards[cardIndex], cardArt, false,
                    false, false, cardRect, out _, 0, -1, cardTint);
            }
        }
    }

    private void DrawPlayerActions()
    {
        var player = game.ActivePlayer;
        var activeHand = game.ActiveHand;
        if (player is HumanPlayer && activeHand != null)
        {
            bool wasGuiEnabled = GUI.enabled;
            GUI.enabled = wasGuiEnabled && playerActionPauseTimer <= 0f;
            if (GUILayout.Button("Dobierz [A]", buttonStyle, GUILayout.Height(32f)))
            {
                game.Hit(human, activeHand);
                StartPlayerActionPause();
            }
            if (GUILayout.Button("Pasuj [S]", buttonStyle, GUILayout.Height(32f)))
            {
                game.Stand(human, activeHand);
                StartPlayerActionPause();
            }

            bool canDouble = activeHand.cards.Count == 2 && !activeHand.doubled && wallet.Money >= activeHand.bet;
            bool canSplit = game.CanSplit(human, activeHand) && wallet.Money >= activeHand.bet;

            if (canDouble && GUILayout.Button("Podwój [D]", buttonStyle, GUILayout.Height(32f)))
                TryDouble(activeHand);
            if (canSplit && GUILayout.Button("Split [F]", buttonStyle, GUILayout.Height(32f)))
                TrySplit(activeHand);
            GUI.enabled = wasGuiEnabled;
        }

        GUILayout.Space(8f);
    }

    private void StartPlayerActionPause()
    {
        playerActionPauseTimer = actionDelay;
    }

    private void DrawResults()
    {
        GUILayout.Label("WYNIKI", headerStyle);
        GUILayout.Label($"Krupier: {game.DealerTotal}", labelStyle);

        foreach (var player in game.players)
        {
            for (int i = 0; i < player.hands.Count; i++)
            {
                var hand = player.hands[i];
                string name = player.hands.Count > 1 ? $"{player.name} [{i + 1}]" : player.name;
                string result = game.GetHandResult(hand);
                int net = Returned(hand) - hand.bet;
                string money = player is HumanPlayer
                    ? (net > 0 ? $"+{net}$" : net < 0 ? $"{net}$" : "0$")
                    : "-";
                GUILayout.Label($"{name}: {result}  ({money})", StyleFor(result));
            }
        }

        if (!string.IsNullOrEmpty(walletLine))
            GUILayout.Label(walletLine, headerStyle);
    }

    private string HandLine(BlackjackHand hand)
    {
        if (hand.cards.Count == 0) return "-";

        string state = "";
        if (hand.bust) state = "  bust";
        else if (hand.IsBlackjack()) state = "  blackjack";
        else if (hand.stand) state = "  pas";

        return $"Wynik: {hand.Calculate()}{state}";
    }

    private void TryStartRound()
    {
        if (!game.CanStartRound || pendingBet <= 0 || !wallet.TryBet(pendingBet))
            return;

        int stake = pendingBet;
        settled = false;
        walletLine = "";
        game.StartNewRound();
        game.PlaceBet(human.hands[0], stake);
        game.PlaceBet(careful.hands[0], stake);
        game.PlaceBet(risky.hands[0], stake);
    }

    private void TryDouble(BlackjackHand hand)
    {
        int extra = hand.bet;
        if (wallet.Money < extra) return;
        if (game.DoubleDown(human, hand))
        {
            wallet.TryBet(extra);
            StartPlayerActionPause();
        }
    }

    private void TrySplit(BlackjackHand hand)
    {
        int extra = hand.bet;
        if (wallet.Money < extra) return;
        if (game.Split(human, hand))
        {
            wallet.TryBet(extra);
            StartPlayerActionPause();
        }
    }

    private void TryInsurance(bool take, int cost)
    {
        if (take && wallet.Money < cost) return;
        if (game.TakeInsurance(human, take) && take && cost > 0)
            wallet.TryBet(cost);
        StartPlayerActionPause();
    }

    private void Settle()
    {
        int before = wallet.Money;
        if (human.insuranceBet > 0)
            wallet.Win(game.GetInsurancePayout(human));

        foreach (var hand in human.hands)
            wallet.Win(Returned(hand));

        int delta = wallet.Money - before;
        string sign = delta > 0 ? $"+{delta}" : delta.ToString();
        walletLine = $"Rozliczenie: {sign}$  (teraz {wallet.Money}$)";
    }

    private int Returned(BlackjackHand hand)
    {
        return (int)(hand.bet * game.GetHandPayout(hand));
    }

    private void ReadKeys()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.spaceKey.wasPressedThisFrame && game.CanStartRound)
        {
            TryStartRound();
            return;
        }

        if (game.WaitingForInsurance(human))
        {
            int cost = human.hands.Count > 0 ? human.hands[0].bet / 2 : 0;
            if (keyboard.aKey.wasPressedThisFrame) TryInsurance(true, cost);
            if (keyboard.sKey.wasPressedThisFrame)
            {
                game.TakeInsurance(human, false);
                StartPlayerActionPause();
            }
            return;
        }

        var hand = game.ActiveHand;
        if (!(game.ActivePlayer is HumanPlayer) || hand == null || playerActionPauseTimer > 0f) return;

        if (keyboard.aKey.wasPressedThisFrame)
        {
            game.Hit(human, hand);
            StartPlayerActionPause();
        }
        if (keyboard.sKey.wasPressedThisFrame)
        {
            game.Stand(human, hand);
            StartPlayerActionPause();
        }
        if (keyboard.dKey.wasPressedThisFrame) TryDouble(hand);
        if (keyboard.fKey.wasPressedThisFrame) TrySplit(hand);
    }

    private GUIStyle StyleFor(string result)
    {
        if (result.StartsWith("Wygrana") || result.StartsWith("Blackjack")) return winStyle;
        if (result.StartsWith("Przegrana")) return loseStyle;
        return pushStyle;
    }

    private void EnsureStyles()
    {
        if (labelStyle != null) return;

        labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
        labelStyle.normal.textColor = Color.white;

        headerStyle = new GUIStyle(labelStyle) { fontSize = 18, fontStyle = FontStyle.Bold };

        winStyle = new GUIStyle(labelStyle);
        winStyle.normal.textColor = new Color(0.55f, 1f, 0.55f);

        loseStyle = new GUIStyle(labelStyle);
        loseStyle.normal.textColor = new Color(1f, 0.55f, 0.5f);

        pushStyle = new GUIStyle(labelStyle);
        pushStyle.normal.textColor = new Color(1f, 0.9f, 0.45f);

        smallStyle = new GUIStyle(labelStyle) { fontSize = 13 };
        smallStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f);

        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, wordWrap = true };
    }
}