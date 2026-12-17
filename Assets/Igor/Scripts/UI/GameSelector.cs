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
    public bool showTemporaryNewGameButton = true;

    void Awake()
    {
        CasinoSave.EnsureLoaded();
        DisableAll();
    }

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

        Rect safe = CasinoVisualsGUI.SafeScreenRect;
        float s = CasinoVisualsGUI.UiScale;
        float margin = Mathf.Round(12f * s);
        float topH = Mathf.Round(34f * s);

        if (showTemporaryNewGameButton)
        {
            Rect resetRect = new Rect(safe.x + margin, safe.y + margin, Mathf.Round(160f * s), topH);
            if (CasinoVisualsGUI.DrawActionButton(resetRect, "menu_new_game", $"Nowa gra ({CasinoSave.DefaultStartMoney}$)", null, true, CasinoPalette.Crimson))
                CasinoSave.NewGame();
        }

        if (showTemporaryLuckToggle)
        {
            float luckW = Mathf.Round(154f * s);
            CasinoLuckBoostGUI.DrawToggleAt(new Rect(safe.xMax - margin - luckW, safe.y + margin, luckW, topH));
        }

        float areaW = Mathf.Min(Mathf.Round(420f * s), Mathf.Max(220f, safe.width - margin * 2f));
        float areaH = Mathf.Min(Mathf.Round(390f * s), Mathf.Max(240f, safe.height - topH - margin * 3f));
        float left = safe.x + (safe.width - areaW) * 0.5f;
        float top = safe.y + topH + margin + (safe.height - topH - margin * 2f - areaH) * 0.5f;

        Rect panelRect = new Rect(left, top, areaW, areaH);
        if (Event.current.type == EventType.Repaint)
            CardDisplayGUI.DrawTableBackground(panelRect);

        var title = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Clamp(Mathf.RoundToInt(24f * s), 16, 32),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        title.normal.textColor = CasinoPalette.Parchment;

        var walletLabel = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Clamp(Mathf.RoundToInt(15f * s), 12, 20),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        walletLabel.normal.textColor = new Color(0.84f, 0.92f, 0.78f);

        float pad = Mathf.Round(26f * s);
        float innerW = areaW - pad * 2f;
        float y = top + Mathf.Round(20f * s);

        GUI.Label(new Rect(left + pad, y, innerW, Mathf.Round(34f * s)), "Wybierz grę", title);
        y += Mathf.Round(34f * s);
        GUI.Label(new Rect(left + pad, y, innerW, Mathf.Round(24f * s)), $"Portfel Kajtka: {CasinoSave.Money}$", walletLabel);
        y += Mathf.Round(36f * s);

        float gap = Mathf.Round(12f * s);
        float btnH = Mathf.Clamp((top + areaH - Mathf.Round(24f * s) - y - gap * 2f) / 3f, 38f, 64f);

        if (CasinoVisualsGUI.DrawActionButton(new Rect(left + pad, y, innerW, btnH), "menu_bj", "Blackjack", null, true, CasinoPalette.Brass))
            LaunchGame(blackjackSceneName, blackjack, () => blackjack.OpenGame());
        y += btnH + gap;

        if (CasinoVisualsGUI.DrawActionButton(new Rect(left + pad, y, innerW, btnH), "menu_poker", "Poker", null, true, CasinoPalette.SageGreen))
            LaunchGame(pokerSceneName, poker, () => poker.OpenGame());
        y += btnH + gap;

        if (CasinoVisualsGUI.DrawActionButton(new Rect(left + pad, y, innerW, btnH), "menu_dice", "Tysiąc", null, true, CasinoPalette.Brass))
            LaunchGame(diceSceneName, diceGame, () => diceGame.OpenGame());
    }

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
