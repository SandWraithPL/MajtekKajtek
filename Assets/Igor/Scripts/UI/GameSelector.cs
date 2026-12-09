using UnityEngine;
using UnityEngine.SceneManagement;

// Tymczasowe menu do testowania gier; docelowo zostanie zastąpione podchodzeniem do stołów 3D w kajucie.
public class GameSelector : MonoBehaviour
{
    public bool showSelection = true;

    [Header("In-Scene Fallback Testers")]
    public BlackjackTester blackjack;
    public PokerTester poker;
    public DiceGameTester diceGame;

    [Header("Standalone Scenes (optional)")]
    public bool loadSeparateScenes = true;
    public string blackjackSceneName = "BlackjackScene";
    public string pokerSceneName = "PokerScene";
    public string diceSceneName = "TysiacScene";

    [Header("Temporary Test UI")]
    public bool showTemporaryLuckToggle = true;

    void Awake() => DisableAll();

    public void ReturnToSelection()
    {
        DisableAll();
        showSelection = true;
    }

    private void DisableAll()
    {
        if (blackjack != null) blackjack.enabled = false;
        if (poker != null) poker.enabled = false;
        if (diceGame != null) diceGame.enabled = false;
    }

    void OnGUI()
    {
        if (!showSelection) return;

        float marginX = Mathf.Min(16f, Screen.width * 0.05f);
        float marginY = Mathf.Min(16f, Screen.height * 0.05f);
        float areaW = Mathf.Min(400f, Mathf.Max(220f, Screen.width - marginX * 2f));
        float areaH = Mathf.Min(360f, Mathf.Max(220f, Screen.height - marginY * 2f));
        float left = (Screen.width - areaW) * 0.5f;
        float top = (Screen.height - areaH) * 0.5f;

        var title = new GUIStyle(GUI.skin.label)
        {
            fontSize = (int)Mathf.Clamp(areaW * 0.068f, 16f, 26f),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        title.normal.textColor = CasinoPalette.Parchment;

        if (showTemporaryLuckToggle)
        {
            GUILayout.BeginArea(new Rect(12f, 14f, Mathf.Max(1f, Screen.width - 24f), 34f));
            CasinoLuckBoostGUI.DrawToggle(null);
            GUILayout.EndArea();
        }

        Rect panelRect = new Rect(left, top, areaW, areaH);
        if (Event.current.type == EventType.Repaint)
            CardDisplayGUI.DrawTableBackground(panelRect);

        float pad = 26f;
        float btnH = Mathf.Clamp((areaH - 130f) / 3f, 42f, 62f);
        GUILayout.BeginArea(new Rect(left + pad, top + 22f, areaW - pad * 2f, areaH - 44f));
        GUILayout.Label("Wybierz grę", title, GUILayout.ExpandWidth(true), GUILayout.Height(36f));
        GUILayout.Space(18f);

        if (CasinoVisualsGUI.DrawActionSlot("menu_bj", "Blackjack", null, true, CasinoPalette.Brass, 0f, btnH))
            LaunchGame(blackjackSceneName, blackjack, () => blackjack.OpenGame());
        GUILayout.Space(12f);

        if (CasinoVisualsGUI.DrawActionSlot("menu_poker", "Poker", null, true, CasinoPalette.SageGreen, 0f, btnH))
            LaunchGame(pokerSceneName, poker, () => poker.OpenGame());
        GUILayout.Space(12f);

        if (CasinoVisualsGUI.DrawActionSlot("menu_dice", "Tysiąc", null, true, CasinoPalette.Brass, 0f, btnH))
            LaunchGame(diceSceneName, diceGame, () => diceGame.OpenGame());

        GUILayout.EndArea();
    }

    // Jeśli osobna scena jest dodana w Build Settings to ją odpala, a jak nie to włącza grę tutaj na scenie
    private void LaunchGame(string sceneName, MonoBehaviour tester, System.Action openAction)
    {
        if (loadSeparateScenes && !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
            return;
        }
        if (tester == null)
        {
            Debug.LogError($"GameSelector nie ma przypisanego skryptu dla {sceneName}.", this);
            return;
        }
        DisableAll();
        openAction();
        showSelection = false;
    }
}
