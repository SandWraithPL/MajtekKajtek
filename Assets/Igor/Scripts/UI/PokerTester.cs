using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public class PokerTester : MonoBehaviour
{
    private static int nextDragGroupId;

    [Tooltip("Optional temporary menu reference. Leave empty when a physical table starts the game.")]
    public GameSelector selector;
    public CardArt cardArt;

    private readonly PokerGame game = new PokerGame();
    private readonly HumanPokerPlayer human = new HumanPokerPlayer { name = "Kajtek", chips = 1000 };
    private readonly CarefulPokerAI ai1 = new CarefulPokerAI { name = "Ostrozny", chips = 1000 };
    private readonly RiskyPokerAI ai2 = new RiskyPokerAI { name = "Ryzykant", chips = 1000 };

    private Vector2 scroll;
    private GUIStyle labelStyle, headerStyle, buttonStyle, smallStyle, winStyle;
    private bool playersInitialized;
    private bool wasHidden = true;

    private readonly HashSet<int> selectedForDiscard = new HashSet<int>();

    // Pokazuje kazda akcje i zatrzymuje dalsze ruchy na chwile.
    private string actionFlash = "";
    private float actionFlashTimer;
    private const float ActionFlashDuration = CasinoGameTiming.ActionPause;

    // Trwaly wynik
    private readonly List<string> lastResultLines = new List<string>();
    private Rect[] humanCardRects = new Rect[0];
    private int dragGroupId;

    private PokerPhase lastPhase;
    private int lastPot;
    private int lastChipsHuman, lastChipsAi1, lastChipsAi2;
    private string lastLogEntry = "";

    void Awake()
    {
        dragGroupId = ++nextDragGroupId;
        InitializePlayers();
        scroll = Vector2.zero;
    }

    public void StartGame()
    {
        InitializePlayers();
        CaptureState();
    }

    private void InitializePlayers()
    {
        if (playersInitialized) return;
        game.players.Add(human);
        game.players.Add(ai1);
        game.players.Add(ai2);
        playersInitialized = true;
    }

    void Update()
    {
        if (selector != null && selector.showSelection)
        {
            wasHidden = true;
            return;
        }

        if (wasHidden)
        {
            wasHidden = false;
            scroll = Vector2.zero;
            selectedForDiscard.Clear();
            CaptureState();
        }

        if (actionFlashTimer > 0f)
        {
            actionFlashTimer -= Time.deltaTime;
            if (actionFlashTimer <= 0f) actionFlash = "";
            return;
        }

        game.Tick(Time.deltaTime);
        DetectChanges();
        ReadKeys();
    }

    private void CaptureState()
    {
        lastPhase = game.phase;
        lastPot = game.pot;
        lastChipsHuman = human.chips;
        lastChipsAi1 = ai1.chips;
        lastChipsAi2 = ai2.chips;
        lastLogEntry = game.log.Count > 0 ? game.log[game.log.Count - 1] : "";
    }

    private void DetectChanges()
    {
        bool newLogEntry = false;
        if (game.log.Count > 0)
        {
            string latestLogEntry = game.log[game.log.Count - 1];
            if (latestLogEntry != lastLogEntry)
            {
                lastLogEntry = latestLogEntry;
                Flash(latestLogEntry);
                newLogEntry = true;
            }
        }
        else
            lastLogEntry = "";

        if (game.phase != lastPhase)
        {
            switch (game.phase)
            {
                case PokerPhase.Dealing:
                    if (!newLogEntry) Flash("Rozdawanie kart.");
                    break;
                case PokerPhase.FirstBetting:
                    if (!newLogEntry) Flash("Pierwsza licytacja.");
                    break;
                case PokerPhase.Draw:
                    if (!newLogEntry) Flash("Faza wymiany kart.");
                    break;
                case PokerPhase.SecondBetting:
                    if (!newLogEntry) Flash("Druga licytacja.");
                    break;
                case PokerPhase.Showdown:
                case PokerPhase.Finished:
                    if (!newLogEntry) Flash("Showdown!");
                    BuildResultLines();
                    break;
            }
            lastPhase = game.phase;
        }

        if (game.pot != lastPot)
        {
            lastPot = game.pot;
            if (!newLogEntry && actionFlashTimer <= 0f) Flash("Pula sie zwieksza.");
        }

        if (human.chips != lastChipsHuman)
        {
            if (!newLogEntry)
                Flash(human.chips > lastChipsHuman ? "Kajtek wygrywa." : "Kajtek stawia zaklad.");
            lastChipsHuman = human.chips;
        }
        if (ai1.chips != lastChipsAi1)
        {
            if (!newLogEntry)
                Flash(ai1.chips > lastChipsAi1 ? "Ostrozny wygrywa." : "Ostrozny stawia zaklad.");
            lastChipsAi1 = ai1.chips;
        }
        if (ai2.chips != lastChipsAi2)
        {
            if (!newLogEntry)
                Flash(ai2.chips > lastChipsAi2 ? "Ryzykant wygrywa." : "Ryzykant stawia zaklad.");
            lastChipsAi2 = ai2.chips;
        }
    }

    private void BuildResultLines()
    {
        lastResultLines.Clear();

        var winners = game.lastPayouts
            .Where(payout => payout.Value > 0)
            .Select(payout => payout.Key.name)
            .ToList();
        if (winners.Count > 0)
            lastResultLines.Add($"Pulę wygrywa: {string.Join(", ", winners)}");
        else
            lastResultLines.Add("Brak wypłaty.");

        if (game.lastRake > 0)
            lastResultLines.Add($"Kasyno pobralo rake: {game.lastRake}$");

        foreach (var p in game.players)
        {
            string status = p.folded ? "pas" : PokerHand.Evaluate(p.hand).Name();
            int payout = game.lastPayouts.ContainsKey(p) ? game.lastPayouts[p] : 0;
            string payoutText = payout > 0 ? $", wygrana {payout}$" : "";
            lastResultLines.Add($"{p.name}: {status}  ({p.chips}${payoutText})");
        }
    }

    private void Flash(string text)
    {
        actionFlash = text;
        actionFlashTimer = ActionFlashDuration;
    }

    void OnGUI()
    {
        if (selector != null && selector.showSelection) return;

        EnsureStyles();

        float marginX = 12f;
        float marginTop = 28f;
        float marginBottom = 12f;
        float panelWidth = Mathf.Max(1f, Screen.width - marginX * 2f);
        float panelHeight = Mathf.Max(1f, Screen.height - marginTop - marginBottom);

        GUILayout.BeginArea(new Rect(marginX, marginTop, panelWidth, panelHeight));
        CasinoLuckBoostGUI.DrawToggle(buttonStyle);
        scroll = GUILayout.BeginScrollView(scroll, false, true,
            GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(false));

        if (selector != null && game.CanStartHand)
        {
            if (GUILayout.Button("Wroc do wyboru gry", buttonStyle, GUILayout.Height(34f)))
                selector.ReturnToSelection();
            GUILayout.Space(6f);
        }

        if (game.CanStartHand)
        {
            string caption = game.phase == PokerPhase.Finished
                ? "Nowa reka [Spacja]"
                : "Rozdaj pierwsza reke [Spacja]";
            if (GUILayout.Button(caption, buttonStyle, GUILayout.Height(38f)))
                StartNewHand();
            GUILayout.Space(6f);
        }

        GUILayout.Label($"Kajtek: {human.chips}$   Ostrozny: {ai1.chips}$   Ryzykant: {ai2.chips}$", headerStyle);
        GUILayout.Label($"Pula: {game.pot}$   Zaklad: {game.currentBet}$   Faza: {PhaseName(game.phase)}", labelStyle);
        if (!string.IsNullOrEmpty(actionFlash))
        {
            GUILayout.Space(6f);
            GUILayout.Label("> " + actionFlash, headerStyle);
        }

        GUILayout.Space(8f);
        DrawPokerTable(Mathf.Max(1f, panelWidth - 20f));

        GUILayout.Space(8f);

        if (game.IsAnimating)
        {
            GUILayout.Label("... trwa wymiana kart ...", headerStyle);
        }
        else if (game.WaitingForDiscard(human))
        {
            int count = selectedForDiscard.Count;
            GUILayout.Label("Kliknij karty, ktore chcesz wymienic (maks. 4).", labelStyle);
            bool wasGuiEnabled = GUI.enabled;
            GUI.enabled = wasGuiEnabled && actionFlashTimer <= 0f;
            if (GUILayout.Button($"Wymien zaznaczone ({count}) [D]", buttonStyle, GUILayout.Height(38f)))
                ApplyHumanDiscard();
            GUI.enabled = wasGuiEnabled;
        }
        else if (game.ActivePlayer is HumanPokerPlayer &&
                 (game.phase == PokerPhase.FirstBetting || game.phase == PokerPhase.SecondBetting))
        {
            int toCall = game.currentBet - human.currentBet;
            GUILayout.Label($"Do wyrownania: {toCall}$", labelStyle);
            bool wasGuiEnabled = GUI.enabled;
            GUI.enabled = wasGuiEnabled && actionFlashTimer <= 0f;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pas [F]", buttonStyle, GUILayout.Height(36f), GUILayout.ExpandWidth(true)))
                ApplyHumanAction(-1, toCall);
            if (GUILayout.Button("Check/Call [C]", buttonStyle, GUILayout.Height(36f), GUILayout.ExpandWidth(true)))
                ApplyHumanAction(toCall, toCall);
            if (GUILayout.Button("Raise [R]", buttonStyle, GUILayout.Height(36f), GUILayout.ExpandWidth(true)))
                ApplyHumanAction(game.currentBet + game.bigBlind * 2, toCall);
            GUILayout.EndHorizontal();
            GUI.enabled = wasGuiEnabled;
        }
        if (game.phase == PokerPhase.Finished && lastResultLines.Count > 0)
        {
            GUILayout.Space(10f);
            GUILayout.Label("WYNIK RUNDY", headerStyle);
            foreach (var line in lastResultLines)
                GUILayout.Label(line, winStyle);
        }

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void StartNewHand()
    {
        selectedForDiscard.Clear();
        lastResultLines.Clear();
        game.StartNewHand();
        CaptureState();
    }

    private string PhaseName(PokerPhase phase)
    {
        switch (phase)
        {
            case PokerPhase.Idle: return "gotowy";
            case PokerPhase.Dealing: return "rozdawanie";
            case PokerPhase.FirstBetting: return "1. licytacja";
            case PokerPhase.Draw: return "wymiana";
            case PokerPhase.SecondBetting: return "2. licytacja";
            case PokerPhase.Showdown: return "showdown";
            case PokerPhase.Finished: return "koniec";
            default: return phase.ToString();
        }
    }

    private void DrawPokerTable(float panelWidth)
    {
        float tableHeight = Mathf.Clamp(Screen.height * 0.43f, 260f, 360f);
        Rect tableRect = GUILayoutUtility.GetRect(panelWidth, tableHeight,
            GUILayout.ExpandWidth(true), GUILayout.Height(tableHeight));
        CardDisplayGUI.DrawTableBackground(tableRect);
        GUI.Label(new Rect(tableRect.x + tableRect.width * 0.4f,
            tableRect.y + tableRect.height * 0.43f, tableRect.width * 0.2f, 24f),
            "POKER", smallStyle);

        DrawPokerSeat(new Rect(tableRect.x + tableRect.width * 0.025f,
            tableRect.y + tableRect.height * 0.05f, tableRect.width * 0.44f,
            tableRect.height * 0.43f), ai1);
        DrawPokerSeat(new Rect(tableRect.x + tableRect.width * 0.535f,
            tableRect.y + tableRect.height * 0.05f, tableRect.width * 0.44f,
            tableRect.height * 0.43f), ai2);
        DrawPokerSeat(new Rect(tableRect.x + tableRect.width * 0.21f,
            tableRect.y + tableRect.height * 0.53f, tableRect.width * 0.58f,
            tableRect.height * 0.44f), human);
    }

    private void DrawPokerSeat(Rect seatRect, PokerPlayer player)
    {
        bool isCurrentTurn = IsDecisionPhase() && game.ActivePlayer == player;
        string status;
        if (player.hand.Count == 0) status = "brak kart";
        else if (player.folded) status = "PAS";
        else if (player.allIn) status = "ALL-IN";
        else if (player is HumanPokerPlayer && game.WaitingForDiscard(player))
            status = "Wybierz karty do wymiany";
        else if (player.hasDiscarded) status = "po wymianie";
        else status = $"stawka {player.currentBet}$";

        Color previousColor = GUI.color;
        if (player.folded)
            GUI.color = new Color(1f, 0.45f, 0.45f);
        else if (isCurrentTurn)
            GUI.color = player is HumanPokerPlayer
                ? new Color(0.55f, 1f, 0.6f)
                : new Color(1f, 0.85f, 0.4f);
        if (isCurrentTurn)
            DrawTurnMarker(seatRect, GUI.color);
        GUI.Label(new Rect(seatRect.x + (isCurrentTurn ? 18f : 0f), seatRect.y,
                seatRect.width - (isCurrentTurn ? 18f : 0f), 30f),
            $"{player.name}  ({player.chips}$) - {status}", labelStyle);
        GUI.color = previousColor;
        if (player.hand.Count == 0)
        {
            GUI.Label(new Rect(seatRect.x, seatRect.y + 30f, seatRect.width, 20f), "-", labelStyle);
            return;
        }

        bool isHuman = player is HumanPokerPlayer;
        bool canSelect = isHuman && actionFlashTimer <= 0f && game.WaitingForDiscard(human);
        bool faceDown = !isHuman && game.phase != PokerPhase.Finished;
        Color cardTint = player.folded
            ? new Color(0.9f, 0.12f, 0.12f, 0.34f)
            : IsDecisionPhase() && !isCurrentTurn
                ? new Color(0.25f, 0.25f, 0.25f, 0.48f)
                : Color.clear;
        float cardWidth = Mathf.Clamp((seatRect.width - 30f) / 5.5f, 20f, 54f);
        float cardHeight = cardWidth * 1.42f;
        float spacing = 3f;
        float totalWidth = player.hand.Count * cardWidth + (player.hand.Count - 1) * spacing;
        float startX = seatRect.x + (seatRect.width - totalWidth) * 0.5f;
        float cardY = seatRect.y + 31f;

        if (isHuman)
            humanCardRects = new Rect[human.hand.Count];

        for (int i = 0; i < player.hand.Count; i++)
        {
            var cardRect = new Rect(startX + i * (cardWidth + spacing), cardY,
                cardWidth, cardHeight);
            bool selected = game.phase == PokerPhase.Draw &&
                (isHuman ? selectedForDiscard.Contains(i) : player.cardsToDiscard.Contains(i));
            bool clicked = CardDisplayGUI.DrawCardAt(player.hand[i], cardArt, faceDown,
                canSelect, selected, cardRect, out bool dragSelected, dragGroupId, i, cardTint);
            if (isHuman)
                humanCardRects[i] = cardRect;
            if (clicked)
                ToggleDiscardSelection(i);
            if (dragSelected)
                SelectDiscardCard(i);
        }
    }

    private void DrawTurnMarker(Rect seatRect, Color markerColor)
    {
        Color previousColor = GUI.color;
        GUI.color = markerColor;
        GUI.Label(new Rect(seatRect.x, seatRect.y, 18f, 28f), "●", headerStyle);
        GUI.color = previousColor;
    }

    private void ToggleDiscardSelection(int index)
    {
        if (selectedForDiscard.Contains(index))
            selectedForDiscard.Remove(index);
        else if (selectedForDiscard.Count < 4)
            selectedForDiscard.Add(index);
    }

    private void SelectDiscardCard(int index)
    {
        if (index >= 0 && !selectedForDiscard.Contains(index) && selectedForDiscard.Count < 4)
            selectedForDiscard.Add(index);
    }

    private void ApplyHumanDiscard()
    {
        if (!game.WaitingForDiscard(human)) return;
        var list = new List<int>(selectedForDiscard);
        selectedForDiscard.Clear();
        game.PerformDiscard(human, list);
        Flash($"Wymieniasz {list.Count} kart.");
    }

    private void ApplyHumanAction(int action, int toCall)
    {
        game.ApplyAction(human, action, toCall);
        if (game.log.Count > 0)
            Flash(game.log[game.log.Count - 1]);
    }

    private bool IsDecisionPhase()
    {
        bool phaseAllowsAction = game.phase == PokerPhase.FirstBetting
            || game.phase == PokerPhase.Draw
            || game.phase == PokerPhase.SecondBetting;
        return phaseAllowsAction && game.players.Count(player => !player.folded) > 1;
    }

    private void ReadKeys()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.spaceKey.wasPressedThisFrame && game.CanStartHand)
        {
            StartNewHand();
            return;
        }

        if (game.WaitingForDiscard(human) && k.dKey.wasPressedThisFrame)
            ApplyHumanDiscard();

        if (!(game.ActivePlayer is HumanPokerPlayer)) return;
        if (game.phase != PokerPhase.FirstBetting && game.phase != PokerPhase.SecondBetting) return;

        int toCall = game.currentBet - human.currentBet;
        if (k.fKey.wasPressedThisFrame) ApplyHumanAction(-1, toCall);
        if (k.cKey.wasPressedThisFrame) ApplyHumanAction(toCall, toCall);
        if (k.rKey.wasPressedThisFrame) ApplyHumanAction(game.currentBet + game.bigBlind * 2, toCall);
    }

    private void EnsureStyles()
    {
        if (labelStyle != null) return;
        labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
        labelStyle.normal.textColor = Color.white;
        headerStyle = new GUIStyle(labelStyle) { fontSize = 18, fontStyle = FontStyle.Bold };
        smallStyle = new GUIStyle(labelStyle) { fontSize = 13 };
        smallStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
        winStyle = new GUIStyle(labelStyle);
        winStyle.normal.textColor = new Color(0.55f, 1f, 0.55f);
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, wordWrap = true };
    }
}