using UnityEngine;
using UnityEngine.SceneManagement;

// Cykl dnia i nocy. Sam dokleja się do sceny ShipScene przy starcie gry,
// więc nie trzeba nic dodawać w edytorze. Słońce (kierunkowe światło) przechodzi
// po niebie, a kolor światła, barwa nieba, mgła i ambient dostosowują się do pory dnia.
// Dodatkowo noc przyciemnia obraz nakładką - w scenie jest baked lighting,
// więc samo światło nie wystarcza żeby zrobić ciemną noc.
[DefaultExecutionOrder(-100)] // nakładka rysuje się POD innymi IMGUI (np. przyciskiem pogody)
public class DayNightCycle : MonoBehaviour
{
    [Header("Czas trwania faz (sekundy) - na test po minucie każda")]
    public float morningDuration = 60f;  // poranek: wschód słońca
    public float noonDuration = 60f;     // południe: słońce wysoko
    public float eveningDuration = 60f;  // wieczór: zachód słońca
    public float nightDuration = 60f;    // noc: słońce pod horyzontem

    [Header("Pozycja słońca na niebie")]
    public float sunriseYaw = 110f;    // azymut słońca o wschodzie
    public float sunsetYaw = -110f;    // azymut słońca o zachodzie
    public float maxElevation = 75f;   // najwyższa wysokość słońca nad horyzontem

    [Header("Kolory")]
    public Color daySunColor = new Color(1f, 0.96f, 0.88f);
    public Color duskSunColor = new Color(1f, 0.55f, 0.3f);    // ciepłe światło przy horyzoncie
    public Color nightSunColor = new Color(0.45f, 0.55f, 0.85f); // blask "księżyca"
    public Color nightSkyTint = new Color(0.02f, 0.03f, 0.07f);
    public Color nightFogColor = new Color(0.01f, 0.02f, 0.05f);
    [Range(0f, 1f)] public float nightAmbient = 0.25f;
    [Range(0f, 1f)] public float nightIntensity = 0.05f;
    [Range(0f, 1f)] public float nightDarkness = 0.5f; // jak mocno ściemniać obraz w nocy (nakładka)

    // fazy: 0 poranek, 1 południe, 2 wieczór, 3 noc - każda to kwadrans cyklu (90 stopni)
    private Light sun;
    private Material skybox;
    private Color daySkyTint;
    private float dayExposure = 1f;
    private Color dayFogColor;
    private float dayFogDensity;
    private float dayAmbient;

    private int phase;
    private float phaseTimer;
    private Texture2D darkTex;
    private float dayness; // 0 = noc, 1 = dzień - liczone w Update, używane też przez nakładkę

    // Dokleja obiekt z cyklem tylko w scenie ShipScene - reszta gry nie jest ruszana.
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
        if (FindFirstObjectByType<DayNightCycle>() != null) return;
        new GameObject("DayNightCycle").AddComponent<DayNightCycle>();
    }

    private void Awake()
    {
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { sun = l; break; }

        if (sun == null)
        {
            Debug.LogWarning("DayNightCycle: nie znaleziono światła kierunkowego, cykl wyłączony.");
            enabled = false;
            return;
        }

        // Kopia materiału nieba, żeby nie nadpisywać oryginalnego assetu na stałe.
        if (RenderSettings.skybox != null)
        {
            skybox = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skybox;
            if (skybox.HasProperty("_Tint")) daySkyTint = skybox.GetColor("_Tint");
            if (skybox.HasProperty("_Exposure")) dayExposure = skybox.GetFloat("_Exposure");
        }

        dayFogColor = RenderSettings.fogColor;
        dayFogDensity = RenderSettings.fogDensity;
        dayAmbient = RenderSettings.ambientIntensity;

        // Dzięki temu dysk słońca na panoramie nieba podąża za naszym światłem.
        RenderSettings.sun = sun;

        darkTex = new Texture2D(1, 1);
        darkTex.SetPixel(0, 0, Color.white);
        darkTex.Apply();
    }

    // Nocna nakładka na ekran - rysowana jako IMGUI, więc działa na całą scenę
    // niezależnie od baked lighting. Rysuje się przed innymi nakładkami (np. pogoda).
    private void OnGUI()
    {
        float alpha = (1f - dayness) * nightDarkness;
        if (alpha <= 0.001f) return;
        // Ciemnoniebieski odcień zamiast czerni - wygląda jak noc, nie jak załoga w worku
        GUI.color = new Color(0.01f, 0.02f, 0.06f, alpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), darkTex);
        GUI.color = Color.white;
    }

    private void Update()
    {
        if (sun == null) return;

        // Liczymy która faza trwa i jak daleko w niej jesteśmy (0..1 w obrębie fazy)
        float duration = phase == 0 ? morningDuration : phase == 1 ? noonDuration : phase == 2 ? eveningDuration : nightDuration;
        phaseTimer += Time.deltaTime;
        if (duration > 0f && phaseTimer >= duration)
        {
            phaseTimer -= duration;
            phase = (phase + 1) % 4;
        }
        float phaseFrac = duration > 0f ? Mathf.Clamp01(phaseTimer / duration) : 0f;

        // Kąt słońca: 0 = wschód, 90 = południe, 180 = zachód, 270 = północ
        float theta = phase * 90f + phaseFrac * 90f;
        float rad = theta * Mathf.Deg2Rad;

        // Wysokość: góra w południe, poniżej zera w nocy (słońce schodzi pod horyzont)
        float elevation = Mathf.Sin(rad) * maxElevation;

        // Azymut: w dzień jedzie ze wschodu na zachód, w nocy kontynuuje ten sam obrót pod spodem
        float yaw = theta <= 180f
            ? Mathf.Lerp(sunriseYaw, sunsetYaw, theta / 180f)
            : Mathf.Lerp(sunsetYaw, sunriseYaw - 360f, (theta - 180f) / 180f);

        sun.transform.rotation = Quaternion.Euler(elevation, yaw, 0f);

        // "dayness": 0 w nocy i na horyzoncie, 1 gdy słońce jest wysoko
        dayness = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-6f, 14f, elevation));
        // "up": jak wysoko słońce - blisko horyzontu światło robi się ciepłe
        float up = Mathf.InverseLerp(0f, 40f, elevation);

        // Światło słoneczne: w nocy zostaje tylko bladą poświatą
        sun.intensity = Mathf.Lerp(nightIntensity, 1f, dayness);
        Color dayCol = Color.Lerp(duskSunColor, daySunColor, up);
        sun.color = Color.Lerp(nightSunColor, dayCol, dayness);

        // Niebo: panoramatyczny skybox ma parametr _Tint - ściemniamy go na noc
        if (skybox != null)
        {
            if (skybox.HasProperty("_Tint"))
            {
                Color tint = Color.Lerp(nightSkyTint, daySkyTint, dayness);
                tint.a = daySkyTint.a;
                skybox.SetColor("_Tint", tint);
            }
            if (skybox.HasProperty("_Exposure"))
                skybox.SetFloat("_Exposure", Mathf.Lerp(0.55f, dayExposure, dayness));
        }

        // Mgła i ambient podążają za światłem
        RenderSettings.fogColor = Color.Lerp(nightFogColor, dayFogColor, dayness);
        RenderSettings.fogDensity = Mathf.Lerp(dayFogDensity * 1.4f, dayFogDensity, dayness);
        RenderSettings.ambientIntensity = Mathf.Lerp(nightAmbient, dayAmbient, dayness);
    }
}
