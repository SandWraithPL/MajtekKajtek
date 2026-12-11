using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Tymczasowy system pogody na statku. Sam dokleja się do sceny ShipScene,
// a w prawym górnym rogu rysuje przycisk do przełączania pogody:
// Słonecznie -> Deszcz -> Sztorm -> z powrotem.
// W Weather Effect wklejasz w inspektorze prefab/obiekt z particle systemem
// (np. deszcz) - będzie się pokazywał przy deszczu i sztormie.
public class ShipWeather : MonoBehaviour
{
    public enum WeatherKind { Sunny, Rain, Storm }

    [Header("Pogoda")]
    public WeatherKind current = WeatherKind.Sunny;

    [Header("Placeholder - przeciągnij tu obiekt z particle systemem (deszcz)")]
    public GameObject weatherEffect;

    // Jak mocno ściemnia obraz: deszcz lekko, sztorm wyraźnie (mruga też "błyskawicami")
    private const float RainDarkness = 0.15f;
    private const float StormDarkness = 0.42f;
    private const float StormRainMultiplier = 2f; // sztorm leje ~2x gęściej niż deszcz

    private Texture2D darkTex;
    private float darkness;
    private float baseEmissionRate = -1f;

    // Menu wyboru pogody - otwierane klawiszem F, sterowane strzałkami i Enterem
    private bool menuOpen;
    private int menuIndex;

    // Ten sam trik co w DayNightCycle - doklejamy się sami tylko do ShipScene.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoSpawn()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        TrySpawn(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TrySpawn(scene);

    private static void TrySpawn(Scene scene)
    {
        if (scene.name != "ShipScene") return;
        if (FindFirstObjectByType<ShipWeather>() != null) return;
        new GameObject("ShipWeather").AddComponent<ShipWeather>();
    }

    private void Awake()
    {
        darkTex = new Texture2D(1, 1);
        darkTex.SetPixel(0, 0, Color.white);
        darkTex.Apply();

        // Zapamiętujemy bazowy strumień cząsteczek, żeby deszcz i sztorm różniły się gęstością
        if (weatherEffect != null)
        {
            var ps = weatherEffect.GetComponent<ParticleSystem>();
            if (ps != null) baseEmissionRate = ps.emission.rateOverTime.constant;
        }
        ApplyWeather();
    }

    private void Update()
    {
        // Przyciemnienie wchodzi i schodzi płynnie
        float target = current == WeatherKind.Storm ? StormDarkness : current == WeatherKind.Rain ? RainDarkness : 0f;
        darkness = Mathf.MoveTowards(darkness, target, Time.deltaTime * 0.6f);

        // Gęstość deszczu: 0 przy słońcu, 1 przy deszczu, 2 przy sztormie
        float rainAmount = current == WeatherKind.Storm ? StormRainMultiplier : current == WeatherKind.Rain ? 1f : 0f;
        if (weatherEffect != null)
        {
            var ps = weatherEffect.GetComponent<ParticleSystem>();
            if (ps != null && baseEmissionRate >= 0f)
            {
                var em = ps.emission;
                em.rateOverTime = baseEmissionRate * rainAmount;
            }
        }

        HandleKeys();
    }

    // Obsługa klawiatury: F/Enter otwiera menu, strzałki wybierają, Enter zatwierdza, Esc/F zamyka
    private void HandleKeys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        bool confirm = kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
        if (confirm)
        {
            if (menuOpen)
            {
                SetWeather((WeatherKind)menuIndex);
                menuOpen = false;
            }
            else
            {
                menuOpen = true;
                menuIndex = (int)current;
            }
        }

        if (kb.escapeKey.wasPressedThisFrame && menuOpen) menuOpen = false;

        if (menuOpen)
        {
            if (kb.upArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                menuIndex = (menuIndex + 2) % 3;
            if (kb.downArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                menuIndex = (menuIndex + 1) % 3;
        }
    }

    private void SetWeather(WeatherKind kind)
    {
        current = kind;
        ApplyWeather();
    }

    private void ApplyWeather()
    {
        if (weatherEffect != null) weatherEffect.SetActive(current != WeatherKind.Sunny);
    }

    private void OnGUI()
    {
        // Ciemna przykrywka na cały ekran - deszcz i sztorm pogarszają widoczność
        if (darkness > 0.001f)
        {
            float a = darkness;
            // Sztorm "miga" - imitacja rozświetleń przy piorunach
            if (current == WeatherKind.Storm)
                a += Mathf.PerlinNoise(Time.time * 4f, 0.37f) * 0.07f;
            GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), darkTex);
            GUI.color = Color.white;
        }

        float btnX = Screen.width - 170f;
        if (!menuOpen)
        {
            // Zamknięte menu - jeden przycisk pokazuje aktualną pogodę, klik/F otwiera wybór
            string label = "Pogoda: " + WeatherName(current) + "  [F]";
            if (GUI.Button(new Rect(btnX, 10f, 160f, 30f), label))
            {
                menuOpen = true;
                menuIndex = (int)current;
            }
            return;
        }

        // Otwarte menu - trzy pozycje, zaznaczona ma ">" z przodu
        string[] names = { "Słonecznie", "Deszcz", "Sztorm" };
        for (int i = 0; i < 3; i++)
        {
            string item = (i == menuIndex ? "> " : "  ") + names[i];
            if (GUI.Button(new Rect(btnX, 10f + i * 30f, 160f, 26f), item))
            {
                SetWeather((WeatherKind)i);
                menuOpen = false;
            }
        }
        GUI.Label(new Rect(btnX, 10f + 3 * 30f + 4f, 170f, 20f), "strzałki + Enter / Esc");
    }

    private static string WeatherName(WeatherKind kind)
        => kind == WeatherKind.Sunny ? "Słonecznie" : kind == WeatherKind.Rain ? "Deszcz" : "Sztorm";
}
