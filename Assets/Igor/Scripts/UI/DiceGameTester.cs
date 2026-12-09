using UnityEngine;
using UnityEngine.InputSystem;

public class DiceGameTester : MonoBehaviour
{
    [Tooltip("Optional temporary menu reference. Leave empty when a physical table starts the game.")]
    public GameSelector selector;
    [Tooltip("Optional dice-face textures indexed from 1 to 6. Unassigned faces are drawn in code.")]
    public Texture2D[] dieFaceTextures = new Texture2D[6];

    private readonly DiceGamePlayer human = new DiceGamePlayer("Kajtek", 1000, true);
    private readonly DiceGamePlayer careful = new DiceGamePlayer("Ostrożny", 1000);
    private readonly DiceGamePlayer risky = new DiceGamePlayer("Ryzykant", 1000, bankTarget: 650);
    private DiceGame game;
    private Vector2 scroll;
    private bool wasHidden = true;

    private GUIStyle labelStyle;
    private GUIStyle headerStyle;
    private GUIStyle buttonStyle;
    private GUIStyle winStyle;

    private readonly int[] animatedFaces = new int[5];
    private readonly int[] placeholderFaces = new int[5];
    private int animatedDiceCount;
    private float rollAnimationTimer;
    private float rollFrameTimer;
    private int placeholderPlayerIndex = int.MinValue;
    private int placeholderTurnPoints = int.MinValue;
    private DiceGamePhase placeholderPhase = (DiceGamePhase)(-1);
    private Texture2D pipTexture;
    private const float RollAnimationDuration = CasinoGameTiming.DiceRollAnimation;

    void Awake()
    {
        game = new DiceGame(new[] { human, careful, risky });
        RandomizePlaceholderFaces();
    }

    public void StartGame()
    {
        if (game == null)
            game = new DiceGame(new[] { human, careful, risky });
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
        }

        if (rollAnimationTimer <= 0f)
        {
            bool wasRolled = game.rolled;
            game.Tick(Time.deltaTime);
            if (!wasRolled && game.rolled)
                BeginRollAnimation();
        }
        UpdatePlaceholderFaces();
        UpdateRollAnimation(Time.deltaTime);
        ReadKeys();
    }

    void OnGUI()
    {
        if (selector != null && selector.showSelection) return;
        EnsureStyles();

        float marginX = 12f;
        float marginTop = 28f;
        float panelWidth = Mathf.Max(1f, Screen.width - marginX * 2f);
        float panelHeight = Mathf.Max(1f, Screen.height - marginTop - 12f);
        GUILayout.BeginArea(new Rect(marginX, marginTop, panelWidth, panelHeight));
        CasinoLuckBoostGUI.DrawToggle(buttonStyle);
        scroll = GUILayout.BeginScrollView(scroll, false, true,
            GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(false));

        if (game.CanStartMatch)
        {
            if (selector != null &&
                GUILayout.Button("Wróć do wyboru gry", buttonStyle, GUILayout.Height(34f)))
                selector.ReturnToSelection();

            GUI.enabled = human.chips >= DiceGame.Ante;
            string startLabel = game.phase == DiceGamePhase.Finished
                ? "Nowa partia [Spacja]"
                : "Rozpocznij partię [Spacja]";
            if (GUILayout.Button(startLabel, buttonStyle, GUILayout.Height(38f)))
                game.StartMatch();
            GUI.enabled = true;
        }

        GUILayout.Label("TYSIĄC", headerStyle);
        GUILayout.Label($"Pula: {game.pot}$   Wpisowe: {DiceGame.Ante}$ od gracza", labelStyle);
        GUILayout.Label("Pierwszy do 1000 pkt wygrywa. Zapiszesz punkty dopiero po uzbieraniu 350 pkt w turze.", labelStyle);
        GUILayout.Label("Punkty: jedynka 100, piątka 50; trójka jedynek 1000, inne trójki: wartość × 100. Czwórki i piątki mnożą wynik.", labelStyle);
        GUILayout.Space(6f);

        GUILayout.Space(8f);
        GUILayout.Label(game.message, headerStyle);
        DrawDiceTable(Mathf.Max(1f, panelWidth - 20f));

        if (game.phase == DiceGamePhase.Playing)
        {
            if (game.CurrentPlayer == human)
            {
                if (rollAnimationTimer > 0f)
                    GUILayout.Label("Kości się toczą...", labelStyle);
                else if (game.bustPending)
                    GUILayout.Label("Brak punktów - tracisz punkty z tej tury.", labelStyle);
                else if (!game.rolled)
                {
                    if (GUILayout.Button(game.dice.Count == 0
                            ? "Rzuć kośćmi [R]"
                            : "Rzuć ponownie [R]",
                            buttonStyle, GUILayout.Height(40f)))
                        RollHumanDice();
                }
                else
                {
                    GUILayout.Label($"Wybrane kości dają: {game.SelectedScore()} pkt", labelStyle);
                    if (GUILayout.Button("Zachowaj wybrane kości", buttonStyle, GUILayout.Height(38f)))
                        game.KeepSelectedDice();
                }

                GUI.enabled = !game.rolled && game.turnPoints >= DiceGame.TurnBankMinimum;
                if (GUILayout.Button("Zapisz punkty i zakończ turę [B]", buttonStyle, GUILayout.Height(38f)))
                    game.BankTurn(human);
                GUI.enabled = true;
            }
            else
                GUILayout.Label(game.rolled && game.selectedDice.Count > 0
                    ? $"{game.CurrentPlayer.name} wybiera kości - zielone ramki oznaczają wybór."
                    : $"Rzuca {game.CurrentPlayer.name}...", labelStyle);
        }
        else if (game.phase == DiceGamePhase.Finished)
            GUILayout.Label($"Zwycięzca: {game.winner.name}.", winStyle);

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawDiceTable(float panelWidth)
    {
        float tableHeight = Mathf.Clamp(Screen.height * 0.44f, 280f, 360f);
        Rect tableRect = GUILayoutUtility.GetRect(panelWidth, tableHeight,
            GUILayout.ExpandWidth(true), GUILayout.Height(tableHeight));
        CardDisplayGUI.DrawTableBackground(tableRect);

        DrawDiceSeat(new Rect(tableRect.x + tableRect.width * 0.035f,
            tableRect.y + tableRect.height * 0.06f, tableRect.width * 0.42f,
            tableRect.height * 0.25f), careful);
        DrawDiceSeat(new Rect(tableRect.x + tableRect.width * 0.545f,
            tableRect.y + tableRect.height * 0.06f, tableRect.width * 0.42f,
            tableRect.height * 0.25f), risky);
        DrawDiceSeat(new Rect(tableRect.x + tableRect.width * 0.3f,
            tableRect.y + tableRect.height * 0.73f, tableRect.width * 0.4f,
            tableRect.height * 0.23f), human);

        GUI.Label(new Rect(tableRect.x + tableRect.width * 0.35f,
            tableRect.y + tableRect.height * 0.35f, tableRect.width * 0.3f, 24f),
            "TYSIĄC - WSPÓLNE KOŚCI", headerStyle);
        Rect diceArea = new Rect(tableRect.x + tableRect.width * 0.06f,
            tableRect.y + tableRect.height * 0.43f, tableRect.width * 0.88f,
            tableRect.height * 0.32f);
        DrawDiceInArea(diceArea);
    }

    private void DrawDiceSeat(Rect seatRect, DiceGamePlayer player)
    {
        bool isCurrentTurn = game.phase == DiceGamePhase.Playing &&
            game.CurrentPlayer == player;
        bool isInMatch = player.inMatch;
        Color previousColor = GUI.color;
        if (isCurrentTurn)
            GUI.color = player.isHuman
                ? new Color(0.55f, 1f, 0.6f)
                : new Color(1f, 0.85f, 0.4f);
        else if (!isInMatch)
            GUI.color = new Color(0.65f, 0.65f, 0.65f);

        if (isCurrentTurn)
            GUI.Label(new Rect(seatRect.x, seatRect.y, 18f, 28f), "●", headerStyle);
        GUI.Label(new Rect(seatRect.x + (isCurrentTurn ? 18f : 0f), seatRect.y,
                seatRect.width - (isCurrentTurn ? 18f : 0f), seatRect.height),
            $"{player.name}\n{(isInMatch ? $"{player.score} / {DiceGame.WinningScore} pkt" : "poza partią")}  -  {player.chips}$",
            headerStyle);
        GUI.color = previousColor;
    }

    private void UpdatePlaceholderFaces()
    {
        if (game.rolled || game.dice.Count > 0)
            return;

        if (placeholderPhase == game.phase &&
            placeholderPlayerIndex == game.currentPlayerIndex &&
            placeholderTurnPoints == game.turnPoints)
            return;

        RandomizePlaceholderFaces();
        placeholderPhase = game.phase;
        placeholderPlayerIndex = game.currentPlayerIndex;
        placeholderTurnPoints = game.turnPoints;
    }

    private void RandomizePlaceholderFaces()
    {
        for (int i = 0; i < placeholderFaces.Length; i++)
            placeholderFaces[i] = Random.Range(1, 7);
    }

    private void DrawDiceInArea(Rect diceArea)
    {
        int[] faces;
        int count;
        bool selectable;
        string diceStatus;

        if (rollAnimationTimer > 0f)
        {
            faces = animatedFaces;
            count = animatedDiceCount;
            selectable = false;
            diceStatus = "Punkty do zapisania: " + game.turnPoints;
        }
        else if (!game.rolled)
        {
            faces = game.dice.Count == 0 ? placeholderFaces : game.dice.ToArray();
            count = faces.Length;
            selectable = false;
            if (game.dice.Count == 0 && game.turnPoints > 0)
                diceStatus = $"Punkty do zapisania: {game.turnPoints} - gorące kości";
            else if (game.dice.Count == 0)
                diceStatus = "Kości gotowe do rzutu";
            else
                diceStatus = $"Kości do ponownego rzutu: {game.dice.Count}";
        }
        else
        {
            faces = game.dice.ToArray();
            count = faces.Length;
            selectable = game.CurrentPlayer == human && !game.bustPending;
            diceStatus = $"Punkty do zapisania: {game.turnPoints}";
        }

        count = Mathf.Clamp(count, 0, faces.Length);
        GUI.Label(new Rect(diceArea.x, diceArea.y, diceArea.width, 22f),
            diceStatus, labelStyle);
        if (count == 0) return;

        float gap = 6f;
        float maxSizeByWidth = (diceArea.width - gap * (count - 1)) / count;
        float dieSize = Mathf.Clamp(
            Mathf.Min(68f, maxSizeByWidth, diceArea.height - 30f), 32f, 68f);
        float rowWidth = count * dieSize + (count - 1) * gap;
        float startX = diceArea.center.x - rowWidth * 0.5f;
        float dieY = diceArea.y + 26f;
        for (int i = 0; i < count; i++)
        {
            Rect dieRect = new Rect(startX + i * (dieSize + gap), dieY, dieSize, dieSize);
            bool selected = game.selectedDice.Contains(i);
            if (selectable && GUI.Button(dieRect, GUIContent.none, GUIStyle.none))
                game.ToggleDie(i);

            Matrix4x4 previousMatrix = GUI.matrix;
            if (rollAnimationTimer > 0f)
            {
                float elapsed = RollAnimationDuration - rollAnimationTimer;
                float rotation = Mathf.Sin(elapsed * 17f + i * 0.8f) * 9f;
                GUIUtility.RotateAroundPivot(rotation, dieRect.center);
            }
            DrawDieFace(dieRect, faces[i], selected);
            GUI.matrix = previousMatrix;
        }
    }

    private void DrawDieFace(Rect rect, int face, bool selected)
    {
        Rect faceRect = new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f);
        Texture2D assignedFace = dieFaceTextures != null && face > 0 && face <= dieFaceTextures.Length
            ? dieFaceTextures[face - 1]
            : null;

        if (assignedFace != null)
            GUI.DrawTexture(faceRect, assignedFace, ScaleMode.ScaleToFit, true);
        else
        {
            DrawDieRectangle(faceRect,
                selected ? new Color(0.48f, 0.9f, 0.52f) : new Color(0.12f, 0.14f, 0.13f));
            Rect inset = new Rect(faceRect.x + 3f, faceRect.y + 3f,
                faceRect.width - 6f, faceRect.height - 6f);
            DrawDieRectangle(inset, new Color(0.97f, 0.96f, 0.91f));
            DrawPips(inset, face);
        }

        Color borderColor = selected
            ? new Color(0.2f, 0.82f, 0.28f)
            : new Color(0.12f, 0.14f, 0.13f);
        DrawDieRectangle(new Rect(faceRect.x, faceRect.y, faceRect.width, 2f), borderColor);
        DrawDieRectangle(new Rect(faceRect.x, faceRect.yMax - 2f, faceRect.width, 2f),
            borderColor);
        DrawDieRectangle(new Rect(faceRect.x, faceRect.y, 2f, faceRect.height),
            borderColor);
        DrawDieRectangle(new Rect(faceRect.xMax - 2f, faceRect.y, 2f, faceRect.height),
            borderColor);
    }

    private void DrawPips(Rect rect, int face)
    {
        EnsurePipTexture();
        float pipSize = rect.width * 0.15f;
        float leftX = 0.27f;
        float rightX = 0.73f;
        float topY = 0.27f;
        float middleY = 0.5f;
        float bottomY = 0.73f;

        if (face == 1)
            DrawPip(rect, 0.5f, middleY, pipSize);
        else if (face == 2 || face == 3)
        {
            DrawPip(rect, leftX, topY, pipSize);
            DrawPip(rect, rightX, bottomY, pipSize);
            if (face == 3)
                DrawPip(rect, 0.5f, middleY, pipSize);
        }
        else if (face >= 4 && face <= 6)
        {
            DrawPip(rect, leftX, topY, pipSize);
            DrawPip(rect, rightX, topY, pipSize);
            DrawPip(rect, leftX, bottomY, pipSize);
            DrawPip(rect, rightX, bottomY, pipSize);
            if (face == 5)
                DrawPip(rect, 0.5f, middleY, pipSize);
            else if (face == 6)
            {
                DrawPip(rect, leftX, middleY, pipSize);
                DrawPip(rect, rightX, middleY, pipSize);
            }
        }
    }

    private void DrawPip(Rect rect, float x, float y, float size)
    {
        var pipRect = new Rect(rect.x + rect.width * x - size * 0.5f,
            rect.y + rect.height * y - size * 0.5f, size, size);
        Color previousColor = GUI.color;
        GUI.color = new Color(0.09f, 0.1f, 0.11f);
        GUI.DrawTexture(pipRect, pipTexture);
        GUI.color = previousColor;
    }

    private void DrawDieRectangle(Rect rect, Color color)
    {
        Color previousColor = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previousColor;
    }

    private void EnsurePipTexture()
    {
        if (pipTexture != null) return;

        const int size = 32;
        pipTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
                float dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                pixels[y * size + x] = dx * dx + dy * dy <= 1f
                    ? Color.white
                    : Color.clear;
            }
        }
        pipTexture.SetPixels(pixels);
        pipTexture.Apply();
    }

    private void OnDestroy()
    {
        if (pipTexture != null)
            Destroy(pipTexture);
    }

    private void RollHumanDice()
    {
        if (game.RollDice(human))
            BeginRollAnimation();
    }

    private void BeginRollAnimation()
    {
        animatedDiceCount = Mathf.Min(game.dice.Count, animatedFaces.Length);
        for (int i = 0; i < animatedDiceCount; i++)
            animatedFaces[i] = Random.Range(1, 7);
        rollAnimationTimer = RollAnimationDuration;
        rollFrameTimer = 0f;
    }

    private void UpdateRollAnimation(float deltaTime)
    {
        if (rollAnimationTimer <= 0f) return;

        rollAnimationTimer = Mathf.Max(0f, rollAnimationTimer - deltaTime);
        rollFrameTimer -= deltaTime;
        if (rollFrameTimer > 0f || rollAnimationTimer <= 0f) return;

        for (int i = 0; i < animatedDiceCount; i++)
            animatedFaces[i] = Random.Range(1, 7);
        rollFrameTimer = 0.07f;
    }

    private void ReadKeys()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.spaceKey.wasPressedThisFrame && game.CanStartMatch)
        {
            game.StartMatch();
            return;
        }

        if (game.phase != DiceGamePhase.Playing || game.CurrentPlayer != human) return;

        if (keyboard.rKey.wasPressedThisFrame && !game.rolled)
            RollHumanDice();
        if (keyboard.bKey.wasPressedThisFrame)
            game.BankTurn(human);
    }

    private void EnsureStyles()
    {
        if (labelStyle != null) return;

        labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
        labelStyle.normal.textColor = Color.white;
        headerStyle = new GUIStyle(labelStyle) { fontSize = 18, fontStyle = FontStyle.Bold };
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, wordWrap = true };
        winStyle = new GUIStyle(headerStyle);
        winStyle.normal.textColor = new Color(0.55f, 1f, 0.55f);
    }
}
