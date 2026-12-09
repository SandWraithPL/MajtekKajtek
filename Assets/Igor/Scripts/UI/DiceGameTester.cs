using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Obsługa stołu Tysiąca: rysowanie graczy z paskami postępu, rzucanie kośćmi i sloty akcji
public class DiceGameTester : MonoBehaviour
{
    [Header("Dice Assets")]
    [Tooltip("Opcjonalne tekstury ścianek 1-6; jak są puste to kropki rysują się z kodu.")]
    public Texture2D[] dieFaceTextures = new Texture2D[6];

    [Header("Integration (3D Table / Standalone Scene)")]
    [Tooltip("Scena do której wraca przycisk wyjścia, jeśli nie używamy GameSelector ani OnExitRequested.")]
    public string returnSceneName = "CasinoTest";
    public System.Action OnExitRequested;

    [Header("Temporary Test Settings")]
    public GameSelector selector;
    public bool showTemporaryLuckToggle = true;
    public bool showExitButton = true;

    private readonly DiceGamePlayer human = new DiceGamePlayer("Kajtek", 1000, true);
    private readonly DiceGamePlayer careful = new DiceGamePlayer("Ostrożny", 1000);
    private readonly DiceGamePlayer risky = new DiceGamePlayer("Ryzykant", 1000, bankTarget: 650);
    private DiceGame game;
    private float humanActionTimer, rollAnimationTimer, rollFrameTimer;
    private int animatedDiceCount, placeholderPlayer = int.MinValue, placeholderTurnPts = int.MinValue;
    private DiceGamePhase placeholderPhase = (DiceGamePhase)(-1);
    private readonly int[] animatedFaces = new int[5], placeholderFaces = new int[5];
    private Texture2D pipTexture;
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

    void Awake() { StartGame(); RandomizePlaceholderFaces(); }
    public void StartGame() { game ??= new DiceGame(new[] { human, careful, risky }); }

    void Update()
    {
        humanActionTimer = Mathf.Max(0f, humanActionTimer - Time.deltaTime);
        if (selector != null && selector.showSelection) return;

        // Gdy nie trwa animacja rzutu ani przerwa po ruchu gracza, puszczamy dalej logikę gry
        if (rollAnimationTimer <= 0f && humanActionTimer <= 0f)
        {
            bool wasRolled = game.rolled;
            int prevPlayer = game.currentPlayerIndex;
            DiceGamePhase prevPhase = game.phase;
            game.Tick(Time.deltaTime);

            if (!wasRolled && game.rolled) BeginRollAnimation();
            if (game.currentPlayerIndex != prevPlayer || game.phase != prevPhase)
                humanActionTimer = Mathf.Max(humanActionTimer, CasinoGameTiming.ActionPause);
        }

        UpdatePlaceholderFaces();
        UpdateRollAnimation(Time.deltaTime);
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
        DrawDiceTable(panelW, tableH);
        GUILayout.Space(Mathf.Round(8f * s));
        DrawBottomActionBar(s);

        GUILayout.EndArea();
    }

    private void DrawTopBar(float s)
    {
        GUILayout.BeginHorizontal(GUILayout.Height(Mathf.Round(32f * s)));
        if (CanExit && CasinoVisualsGUI.DrawActionSlot("dice_exit", "←", null, game.CanStartMatch, CasinoPalette.Brass, Mathf.Round(44f * s), Mathf.Round(30f * s)))
            ExitGame();

        GUILayout.FlexibleSpace();
        GUILayout.Label(game.pot > 0 ? $"Pula: {game.pot}$" : $"Wpisowe: {DiceGame.Ante}$", headerStyle, GUILayout.Height(Mathf.Round(30f * s)));
        GUILayout.FlexibleSpace();

        if (showTemporaryLuckToggle) CasinoLuckBoostGUI.DrawToggleInline();
        GUILayout.EndHorizontal();
    }

    private void DrawDiceTable(float panelW, float tableH)
    {
        Rect table = GUILayoutUtility.GetRect(panelW, tableH, GUILayout.ExpandWidth(true), GUILayout.Height(tableH));
        CardDisplayGUI.DrawTableBackground(table);

        DrawDiceSeat(new Rect(table.x + table.width * 0.025f, table.y + table.height * 0.04f, table.width * 0.45f, table.height * 0.25f), careful);
        DrawDiceSeat(new Rect(table.x + table.width * 0.525f, table.y + table.height * 0.04f, table.width * 0.45f, table.height * 0.25f), risky);
        DrawTurnBarAndDice(new Rect(table.x + table.width * 0.06f, table.y + table.height * 0.32f, table.width * 0.88f, table.height * 0.36f));
        DrawDiceSeat(new Rect(table.x + table.width * 0.20f, table.y + table.height * 0.71f, table.width * 0.60f, table.height * 0.25f), human);
    }

    private void DrawDiceSeat(Rect seatRect, DiceGamePlayer player)
    {
        bool playing = game.phase == DiceGamePhase.Playing;
        bool isTurn = playing && game.CurrentPlayer == player;
        bool isWin = game.phase == DiceGamePhase.Finished && game.winner == player;
        bool isOut = game.phase != DiceGamePhase.Idle && !player.inMatch;
        bool isDim = isOut || (playing && !isTurn) || (game.phase == DiceGamePhase.Finished && !isWin);

        CasinoVisualsGUI.DrawSeatFrame(seatRect, player, isTurn, player.isHuman, isDim, isWin, isOut);

        float pad = 10f;
        CasinoVisualsGUI.DrawSeatHeader(new Rect(seatRect.x + pad, seatRect.y + 4f, seatRect.width - pad * 2f, 22f),
            player.name, isOut ? new Color(0.65f, 0.65f, 0.65f) : isWin ? new Color(1f, 0.92f, 0.45f) : CasinoPalette.Parchment,
            $"{player.chips}$", new Color(0.75f, 0.95f, 0.78f));

        float barY = seatRect.y + 30f, barH = Mathf.Min(16f, seatRect.height * 0.22f);
        Color fill = isWin ? new Color(0.95f, 0.82f, 0.25f) : player.isHuman ? new Color(0.32f, 0.84f, 0.42f) : new Color(0.38f, 0.72f, 0.88f);
        CasinoVisualsGUI.DrawProgressBar(new Rect(seatRect.x + pad, barY, seatRect.width - pad * 2f, barH),
            player.inMatch ? (float)player.score / DiceGame.WinningScore : 0f, null, fill, new Color(0.04f, 0.10f, 0.07f, 0.85f));

        string scoreText = isOut ? "-" : isWin ? $"{player.score} / {DiceGame.WinningScore}  ★" : $"{player.score} / {DiceGame.WinningScore}";
        CasinoVisualsGUI.DrawPill(new Rect(seatRect.x + pad, Mathf.Min(seatRect.yMax - 24f, barY + barH + 4f), seatRect.width - pad * 2f, 20f),
            scoreText, isWin ? new Color(0.20f, 0.54f, 0.24f, 0.92f) : new Color(0.08f, 0.16f, 0.12f, 0.82f),
            isWin ? new Color(1f, 0.95f, 0.65f) : Color.white, 11);
    }

    private void DrawTurnBarAndDice(Rect centerArea)
    {
        int preview = game.rolled && game.CurrentPlayer == human && !game.bustPending ? game.SelectedScore() : 0;
        int shown = game.turnPoints + preview;
        float barW = Mathf.Min(260f, centerArea.width * 0.68f);
        Rect barRect = new Rect(centerArea.center.x - barW * 0.5f, centerArea.y + 4f, barW, 20f);
        float maxBar = Mathf.Max(600f, shown);

        if (game.phase == DiceGamePhase.Playing)
        {
            Color col = game.bustPending ? new Color(0.85f, 0.20f, 0.20f)
                : shown >= DiceGame.TurnBankMinimum ? new Color(0.32f, 0.86f, 0.42f) : new Color(0.88f, 0.72f, 0.24f);
            CasinoVisualsGUI.DrawProgressBar(barRect, shown / maxBar, DiceGame.TurnBankMinimum / maxBar, col, new Color(0.05f, 0.12f, 0.08f, 0.85f));

            string lbl = game.bustPending ? "✕  0" : preview > 0 ? $"{game.turnPoints} + {preview} / {DiceGame.TurnBankMinimum}" : $"{game.turnPoints} / {DiceGame.TurnBankMinimum}";
            CasinoVisualsGUI.DrawPill(barRect, lbl, new Color(0f, 0f, 0f, 0.28f), Color.white, 11);
        }

        DrawDiceInArea(new Rect(centerArea.x, centerArea.y + 30f, centerArea.width, centerArea.height - 34f));
    }

    private void UpdatePlaceholderFaces()
    {
        if (game.rolled || game.dice.Count > 0) return;
        if (placeholderPhase == game.phase && placeholderPlayer == game.currentPlayerIndex && placeholderTurnPts == game.turnPoints) return;
        RandomizePlaceholderFaces();
        placeholderPhase = game.phase;
        placeholderPlayer = game.currentPlayerIndex;
        placeholderTurnPts = game.turnPoints;
    }

    private void RandomizePlaceholderFaces() { for (int i = 0; i < placeholderFaces.Length; i++) placeholderFaces[i] = Random.Range(1, 7); }

    private void DrawDiceInArea(Rect diceArea)
    {
        bool rolling = rollAnimationTimer > 0f;
        int[] faces = rolling ? animatedFaces : (!game.rolled && game.dice.Count == 0) ? placeholderFaces : game.dice.ToArray();
        int count = Mathf.Clamp(rolling ? animatedDiceCount : faces.Length, 0, faces.Length);
        if (count == 0) return;

        bool dimmed = !rolling && !game.rolled;
        bool selectable = !rolling && game.rolled && game.CurrentPlayer == human && !game.bustPending && humanActionTimer <= 0f;
        float dieSize = Mathf.Clamp(Mathf.Min(68f, Mathf.Min((diceArea.width - 8f * (count - 1)) / count, diceArea.height - 12f)), 32f, 68f);
        float rowW = count * dieSize + (count - 1) * 8f;
        float startX = diceArea.center.x - rowW * 0.5f, dieY = diceArea.center.y - dieSize * 0.5f;

        // Przed rzutem wystarczy kliknąć w przyciemnione kości na stole, żeby rzucić
        bool clickToRoll = !game.rolled && !rolling && game.phase == DiceGamePhase.Playing
            && game.CurrentPlayer == human && !game.bustPending && humanActionTimer <= 0f;
        Rect rowRect = new Rect(startX, dieY, rowW, dieSize);
        bool rowHovered = clickToRoll && rowRect.Contains(Event.current.mousePosition);
        if (clickToRoll && GUI.Button(rowRect, GUIContent.none, GUIStyle.none)) RollHumanDice();

        for (int i = 0; i < count; i++)
        {
            Rect dieRect = new Rect(startX + i * (dieSize + 8f), dieY, dieSize, dieSize);
            bool selected = game.selectedDice.Contains(i);
            bool hovered = (selectable && dieRect.Contains(Event.current.mousePosition)) || rowHovered;
            dieRect.y -= selected ? 6f : hovered ? 2f : 0f;

            if (!clickToRoll)
            {
                bool prev = GUI.enabled;
                GUI.enabled = prev && selectable;
                if (GUI.Button(dieRect, GUIContent.none, GUIStyle.none)) game.ToggleDie(i);
                GUI.enabled = prev;
            }

            Matrix4x4 prevMatrix = GUI.matrix;
            if (rolling)
                GUIUtility.RotateAroundPivot(Mathf.Sin((CasinoGameTiming.DiceRollAnimation - rollAnimationTimer) * 18f + i * 0.8f) * 10f, dieRect.center);
            DrawDieFace(dieRect, faces[i], selected, game.bustPending, dimmed, hovered);
            GUI.matrix = prevMatrix;
        }
    }

    private void DrawDieFace(Rect rect, int face, bool selected, bool busted, bool dimmed, bool hovered)
    {
        Rect faceRect = new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f);
        Texture2D tex = dieFaceTextures != null && face > 0 && face <= dieFaceTextures.Length ? dieFaceTextures[face - 1] : null;

        if (tex != null) GUI.DrawTexture(faceRect, tex, ScaleMode.ScaleToFit, true);
        else
        {
            Color selCol = Color.Lerp(new Color(0.35f, 0.72f, 0.4f), new Color(0.62f, 1f, 0.68f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
            DrawRect(faceRect, selected ? selCol : new Color(0.12f, 0.14f, 0.13f));
            Rect inset = new Rect(faceRect.x + 3f, faceRect.y + 3f, faceRect.width - 6f, faceRect.height - 6f);
            DrawRect(inset, new Color(0.97f, 0.96f, 0.91f));
            DrawPips(inset, face);
        }

        if (busted) DrawRect(faceRect, new Color(0.9f, 0.12f, 0.12f, 0.45f));
        else if (dimmed) DrawRect(faceRect, new Color(0.05f, 0.08f, 0.06f, 0.45f));

        Color border = busted ? new Color(0.95f, 0.15f, 0.15f)
            : selected ? Color.Lerp(new Color(0.20f, 0.70f, 0.30f), new Color(0.35f, 1f, 0.48f), 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f))
            : hovered ? new Color(0.88f, 0.95f, 0.45f) : new Color(0.12f, 0.14f, 0.13f);
        CardDisplayGUI.DrawBorder(faceRect, border, selected || busted ? 2.5f : 1.5f);
    }

    private void DrawBottomActionBar(float s)
    {
        bool canAct = humanActionTimer <= 0f && rollAnimationTimer <= 0f && !game.bustPending;
        bool humanTurn = game.phase == DiceGamePhase.Playing && game.CurrentPlayer == human;
        int selScore = game.rolled && humanTurn ? game.SelectedScore() : 0;

        float slotH = Mathf.Round(40f * s);
        GUILayout.BeginHorizontal(GUILayout.Height(Mathf.Round(42f * s)));

        if (game.CanStartMatch)
        {
            string label = game.phase == DiceGamePhase.Finished ? $"Nowa partia ({DiceGame.Ante}$)" : $"Graj ({DiceGame.Ante}$)";
            if (CasinoVisualsGUI.DrawActionSlot("dice_primary", label, "Spacja", humanActionTimer <= 0f && human.chips >= DiceGame.Ante, CasinoPalette.SageGreen, 0f, slotH))
                StartHumanMatch();
        }
        else if (CasinoVisualsGUI.DrawActionSlot("dice_primary", "Rzut", "R", canAct && humanTurn && !game.rolled, CasinoPalette.SageGreen, 0f, slotH))
            RollHumanDice();

        if (CasinoVisualsGUI.DrawActionSlot("dice_keep", selScore > 0 ? $"✓ Zachowaj (+{selScore})" : "✓ Zachowaj", "E",
            canAct && humanTurn && game.rolled && selScore > 0, CasinoPalette.Brass, 0f, slotH))
            KeepHumanDice();

        bool canBank = canAct && humanTurn && game.CanBankWithSelection(human);
        int bankAmt = game.rolled ? game.turnPoints + selScore : game.turnPoints;
        if (CasinoVisualsGUI.DrawActionSlot("dice_bank", canBank ? $"Zapisz (+{bankAmt})" : "Zapisz", "B", canBank, CasinoPalette.Brass, 0f, slotH))
        {
            if (game.rolled) KeepAndBankHumanTurn();
            else BankHumanTurn();
        }

        GUILayout.EndHorizontal();
    }

    private void DrawPips(Rect rect, int face)
    {
        EnsurePipTexture();
        float sz = rect.width * 0.15f;
        if (face == 1) DrawPip(rect, 0.5f, 0.5f, sz);
        else if (face == 2 || face == 3) { DrawPip(rect, 0.27f, 0.27f, sz); DrawPip(rect, 0.73f, 0.73f, sz); if (face == 3) DrawPip(rect, 0.5f, 0.5f, sz); }
        else if (face is >= 4 and <= 6)
        {
            DrawPip(rect, 0.27f, 0.27f, sz); DrawPip(rect, 0.73f, 0.27f, sz);
            DrawPip(rect, 0.27f, 0.73f, sz); DrawPip(rect, 0.73f, 0.73f, sz);
            if (face == 5) DrawPip(rect, 0.5f, 0.5f, sz);
            else if (face == 6) { DrawPip(rect, 0.27f, 0.5f, sz); DrawPip(rect, 0.73f, 0.5f, sz); }
        }
    }

    private void DrawPip(Rect rect, float x, float y, float size)
    {
        Color prev = GUI.color;
        GUI.color = new Color(0.09f, 0.1f, 0.11f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * x - size * 0.5f, rect.y + rect.height * y - size * 0.5f, size, size), pipTexture);
        GUI.color = prev;
    }

    private void DrawRect(Rect rect, Color color) { Color prev = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = prev; }

    private void EnsurePipTexture()
    {
        if (pipTexture != null) return;
        const int size = 32;
        pipTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f), dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                px[y * size + x] = dx * dx + dy * dy <= 1f ? Color.white : Color.clear;
            }
        pipTexture.SetPixels(px);
        pipTexture.Apply();
    }

    private void OnDestroy() { if (pipTexture != null) Destroy(pipTexture); }

    private void RollHumanDice() { if (humanActionTimer <= 0f && game.RollDice(human)) { BeginRollAnimation(); humanActionTimer = CasinoGameTiming.ActionPause; } }
    private void KeepHumanDice() { if (humanActionTimer <= 0f && game.KeepSelectedDice()) humanActionTimer = CasinoGameTiming.ActionPause; }
    private void BankHumanTurn() { if (humanActionTimer <= 0f && game.BankTurn(human)) humanActionTimer = CasinoGameTiming.ActionPause; }
    private void KeepAndBankHumanTurn() { if (humanActionTimer <= 0f && game.KeepAndBankTurn(human)) humanActionTimer = CasinoGameTiming.ActionPause; }
    private void StartHumanMatch() { if (humanActionTimer <= 0f && game.StartMatch()) humanActionTimer = CasinoGameTiming.ActionPause; }

    private void BeginRollAnimation()
    {
        animatedDiceCount = Mathf.Min(game.dice.Count, animatedFaces.Length);
        for (int i = 0; i < animatedDiceCount; i++) animatedFaces[i] = Random.Range(1, 7);
        rollAnimationTimer = CasinoGameTiming.DiceRollAnimation;
        rollFrameTimer = 0f;
    }

    private void UpdateRollAnimation(float dt)
    {
        if (rollAnimationTimer <= 0f) return;
        rollAnimationTimer = Mathf.Max(0f, rollAnimationTimer - dt);
        rollFrameTimer -= dt;
        if (rollFrameTimer > 0f || rollAnimationTimer <= 0f) return;
        for (int i = 0; i < animatedDiceCount; i++) animatedFaces[i] = Random.Range(1, 7);
        rollFrameTimer = 0.07f;
    }

    private void ReadKeys()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.spaceKey.wasPressedThisFrame && game.CanStartMatch && humanActionTimer <= 0f) { StartHumanMatch(); return; }
        if (humanActionTimer > 0f || rollAnimationTimer > 0f || game.bustPending) return;
        if (game.phase != DiceGamePhase.Playing || game.CurrentPlayer != human) return;

        if (k.rKey.wasPressedThisFrame && !game.rolled) RollHumanDice();
        if (k.eKey.wasPressedThisFrame && game.rolled && game.SelectedScore() > 0) KeepHumanDice();
        if (k.bKey.wasPressedThisFrame) { if (game.rolled) KeepAndBankHumanTurn(); else BankHumanTurn(); }
    }
}
