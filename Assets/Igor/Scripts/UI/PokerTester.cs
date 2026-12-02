using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PokerTester : MonoBehaviour
{
    public GameSelector selector;

    private readonly PokerGame game = new PokerGame();
    private readonly HumanPokerPlayer human = new HumanPokerPlayer { name = "Kajtek", chips = 1000 };
    private readonly CarefulPokerAI ai1 = new CarefulPokerAI { name = "Ostrozny", chips = 1000 };
    private readonly RiskyPokerAI ai2 = new RiskyPokerAI { name = "Ryzykant", chips = 1000 };

    private Vector2 scroll;
    private GUIStyle labelStyle, headerStyle, buttonStyle, smallStyle, winStyle;
    private bool playersInitialized;
    private bool wasHidden = true;

    private readonly HashSet<int> selectedForDiscard = new HashSet<int>();

    // Animacja 0.5 s przed kazda akcja
    private string actionFlash = "";
    private float actionFlashTimer;
    private const float ActionFlashDuration = 0.5f;

    // Trwaly wynik
    private readonly List<string> lastResultLines = new List<string>();

    private PokerPhase lastPhase;
    private int lastPot;
    private int lastChipsHuman, lastChipsAi1, lastChipsAi2;

    void Awake()
    {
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
    }

    private void DetectChanges()
    {
        if (game.phase != lastPhase)
        {
            switch (game.phase)
            {
                case PokerPhase.FirstBetting: Flash("Pierwsza licytacja."); break;
                case PokerPhase.Draw: Flash("Faza wymiany kart."); break;
                case PokerPhase.SecondBetting: Flash("Druga licytacja."); break;
                case PokerPhase.Showdown:
                case PokerPhase.Finished:
                    Flash("Showdown!");
                    BuildResultLines();
                    break;
            }
            lastPhase = game.phase;
        }

        if (game.pot != lastPot)
        {
            lastPot = game.pot;
            if (actionFlashTimer <= 0f) Flash("Pula sie zwieksza.");
        }

        if (human.chips != lastChipsHuman)
        {
            Flash(human.chips > lastChipsHuman ? "Kajtek wygrywa." : "Kajtek stawia zaklad.");
            lastChipsHuman = human.chips;
        }
        if (ai1.chips != lastChipsAi1)
        {
            Flash(ai1.chips > lastChipsAi1 ? "Ostrozny wygrywa." : "Ostrozny stawia zaklad.");
            lastChipsAi1 = ai1.chips;
        }
        if (ai2.chips != lastChipsAi2)
        {
            Flash(ai2.chips > lastChipsAi2 ? "Ryzykant wygrywa." : "Ryzykant stawia zaklad.");
            lastChipsAi2 = ai2.chips;
        }
    }

    private void BuildResultLines()
    {
        lastResultLines.Clear();

        PokerPlayer winner = null;
        PokerHand bestHand = null;

        foreach (var p in game.players)
        {
            if (p.folded) continue;
            var eval = PokerHand.Evaluate(p.hand);
            if (bestHand == null || PokerHand.Compare(eval, bestHand) > 0)
            {
                bestHand = eval;
                winner = p;
            }
        }

        if (winner != null)
            lastResultLines.Add($"Wygrywa: {winner.name} - {bestHand.Name()}");
        else
            lastResultLines.Add("Brak zwyciezcy.");

        if (game.lastRake > 0)
            lastResultLines.Add($"Kasyno pobralo rake: {game.lastRake}$");

        foreach (var p in game.players)
        {
            string status = p.folded ? "pas" : PokerHand.Evaluate(p.hand).Name();
            lastResultLines.Add($"{p.name}: {status}  ({p.chips}$)");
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

        GUILayout.Space(10f);

        foreach (var p in game.players)
        {
            string status;
            if (p.hand.Count == 0) status = "brak kart";
            else if (p.folded) status = "PAS";
            else if (p.allIn) status = "ALL-IN";
            else if (game.WaitingForDiscard(p)) status = "Twoja kolej: wybierz karty";
            else if (p.hasDiscarded) status = "po wymianie";
            else status = $"zaklad {p.currentBet}$";

            GUILayout.Label($"{p.name}  ({p.chips}$)  - {status}", labelStyle);

            if (p is HumanPokerPlayer) DrawHumanHand();
            else DrawAICards(p);

            GUILayout.Space(4f);
        }

        GUILayout.Space(8f);

        if (game.IsAnimating)
        {
            GUILayout.Label("... trwa wymiana kart ...", headerStyle);
        }
        else if (game.WaitingForDiscard(human))
        {
            int count = selectedForDiscard.Count;
            GUILayout.Label("Kliknij karty, ktore chcesz wymienic (maks. 4).", labelStyle);
            if (GUILayout.Button($"Wymien zaznaczone ({count}) [D]", buttonStyle, GUILayout.Height(38f)))
                ApplyHumanDiscard();
        }
        else if (game.ActivePlayer is HumanPokerPlayer &&
                 (game.phase == PokerPhase.FirstBetting || game.phase == PokerPhase.SecondBetting))
        {
            int toCall = game.currentBet - human.currentBet;
            GUILayout.Label($"Do wyrownania: {toCall}$", labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pas [F]", buttonStyle, GUILayout.Height(36f), GUILayout.ExpandWidth(true)))
                game.ApplyAction(human, -1, toCall);
            if (GUILayout.Button("Check/Call [C]", buttonStyle, GUILayout.Height(36f), GUILayout.ExpandWidth(true)))
                game.ApplyAction(human, toCall, toCall);
            if (GUILayout.Button("Raise [R]", buttonStyle, GUILayout.Height(36f), GUILayout.ExpandWidth(true)))
                game.ApplyAction(human, game.currentBet + game.bigBlind * 2, toCall);
            GUILayout.EndHorizontal();
        }
        else if (game.ActivePlayer != null && !(game.ActivePlayer is HumanPokerPlayer))
        {
            GUILayout.Label($"Tura: {game.ActivePlayer.name}...", smallStyle);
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
            case PokerPhase.FirstBetting: return "1. licytacja";
            case PokerPhase.Draw: return "wymiana";
            case PokerPhase.SecondBetting: return "2. licytacja";
            case PokerPhase.Showdown: return "showdown";
            case PokerPhase.Finished: return "koniec";
            default: return phase.ToString();
        }
    }

    private void DrawHumanHand()
    {
        if (human.hand.Count == 0) { GUILayout.Label("-", labelStyle); return; }

        GUILayout.BeginHorizontal();
        for (int i = 0; i < human.hand.Count; i++)
        {
            bool selected = selectedForDiscard.Contains(i);
            string label = (selected ? "v " : "") + human.hand[i].ToString();
            var style = selected ? headerStyle : labelStyle;

            if (game.WaitingForDiscard(human))
            {
                if (GUILayout.Button(label, buttonStyle, GUILayout.Width(70f), GUILayout.Height(40f)))
                {
                    if (selected) selectedForDiscard.Remove(i);
                    else if (selectedForDiscard.Count < 4) selectedForDiscard.Add(i);
                }
            }
            else
            {
                GUILayout.Label(label, style, GUILayout.Width(70f));
            }
        }
        GUILayout.EndHorizontal();
    }

    private void DrawAICards(PokerPlayer p)
    {
        if (p.hand.Count == 0) { GUILayout.Label("-", labelStyle); return; }
        string cards;
        if (game.phase == PokerPhase.Finished)
            cards = string.Join("  ", p.hand);
        else
        {
            cards = "";
            for (int i = 0; i < p.hand.Count; i++) cards += "?? ";
        }
        GUILayout.Label(cards, labelStyle);
    }

    private void ApplyHumanDiscard()
    {
        if (!game.WaitingForDiscard(human)) return;
        var list = new List<int>(selectedForDiscard);
        selectedForDiscard.Clear();
        game.PerformDiscard(human, list);
        Flash($"Wymieniasz {list.Count} kart.");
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
        if (k.fKey.wasPressedThisFrame) game.ApplyAction(human, -1, toCall);
        if (k.cKey.wasPressedThisFrame) game.ApplyAction(human, toCall, toCall);
        if (k.rKey.wasPressedThisFrame) game.ApplyAction(human, game.currentBet + game.bigBlind * 2, toCall);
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