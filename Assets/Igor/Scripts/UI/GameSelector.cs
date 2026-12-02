using UnityEngine;

public class GameSelector : MonoBehaviour
{
    public bool showSelection = true;
    public BlackjackTester blackjack;
    public PokerTester poker;

    void Awake()
    {
        if (blackjack != null) blackjack.enabled = false;
        if (poker != null) poker.enabled = false;
    }

    public void ReturnToSelection()
    {
        if (blackjack != null) blackjack.enabled = false;
        if (poker != null) poker.enabled = false;
        showSelection = true;
    }

    void OnGUI()
    {
        if (!showSelection) return;

        float marginX = Mathf.Min(16f, Screen.width * 0.05f);
        float marginY = Mathf.Min(16f, Screen.height * 0.05f);
        float areaWidth = Mathf.Min(440f, Mathf.Max(1f, Screen.width - marginX * 2f));
        float areaHeight = Mathf.Min(320f, Mathf.Max(1f, Screen.height - marginY * 2f));
        float areaLeft = (Screen.width - areaWidth) / 2f;
        float areaTop = (Screen.height - areaHeight) / 2f;
        float buttonHeight = Mathf.Min(70f, areaHeight * 0.24f);

        var title = new GUIStyle(GUI.skin.label)
        {
            fontSize = (int)Mathf.Clamp(areaWidth * 0.08f, 12f, 30f),
            alignment = TextAnchor.MiddleCenter
        };
        title.normal.textColor = Color.white;

        var btn = new GUIStyle(GUI.skin.button)
        {
            fontSize = (int)Mathf.Clamp(areaWidth * 0.06f, 12f, 22f),
            wordWrap = true
        };

        GUILayout.BeginArea(new Rect(areaLeft, areaTop, areaWidth, areaHeight));
        GUILayout.Label("Wybierz grę", title, GUILayout.ExpandWidth(true), GUILayout.Height(Mathf.Min(40f, areaHeight * 0.15f)));
        GUILayout.Space(Mathf.Min(30f, areaHeight * 0.08f));

        if (GUILayout.Button("Blackjack", btn, GUILayout.ExpandWidth(true), GUILayout.Height(buttonHeight)))
        {
            if (blackjack == null)
                Debug.LogError("GameSelector nie ma przypisanego BlackjackTester.", this);
            else
            {
                if (poker != null) poker.enabled = false;
                blackjack.enabled = true;
                showSelection = false;
            }
        }

        GUILayout.Space(Mathf.Min(20f, areaHeight * 0.05f));

        if (GUILayout.Button("Poker", btn, GUILayout.ExpandWidth(true), GUILayout.Height(buttonHeight)))
        {
            if (poker == null)
                Debug.LogError("GameSelector nie ma przypisanego PokerTester.", this);
            else
            {
                if (blackjack != null) blackjack.enabled = false;
                poker.StartGame();
                poker.enabled = true;
                showSelection = false;
            }
        }

        GUILayout.EndArea();
    }
}