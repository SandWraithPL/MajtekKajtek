using System;
using System.IO;
using UnityEngine;

// Wspólny portfel Kajtka - każda gra hazardowa korzysta z tego samego obiektu
public class Wallet
{
    public int Money { get; private set; }

    public Wallet(int startMoney = 100) { Money = Math.Max(0, startMoney); }

    // Próbuje pobrać stawkę; zwraca false jeśli gracz nie ma tyle pieniędzy
    public bool TryBet(int amount)
    {
        if (amount <= 0 || amount > Money) return false;
        Money -= amount;
        return true;
    }

    public void Win(int amount) { if (amount > 0) Money += amount; }
    public void Push(int amount) { if (amount > 0) Money += amount; }

    // Ustawia dokładną kwotę (przydatne przy synchronizacji po rozdaniu albo wczytaniu zapisu)
    public void SetMoney(int amount) => Money = Math.Max(0, amount);
}

// Struktura zapisu gry w JSON - w przyszłości wystarczy tu dopisywać kolejne pola (dzień, upomnienia, zadania, pozycja, NPC itd.)
[Serializable]
public class CasinoSaveData
{
    public int version = 1;
    public int playerMoney = CasinoSave.DefaultStartMoney;
}

// Prosty zapis i odczyt stanu Kajtka w pliku JSON (baza pod przyszłe Nowa Gra / Wczytaj Grę / Zapisz Grę)
public static class CasinoSave
{
    public const int DefaultStartMoney = 1000;
    public const string DefaultSlot = "kajtek_save";

    private static readonly Wallet sharedWallet = new Wallet(DefaultStartMoney);
    private static CasinoSaveData data = new CasinoSaveData();
    private static bool loaded;

    // Wspólny portfel dla Blackjacka, Pokera i Tysiąca (automatycznie wczytuje zapis przy pierwszym użyciu)
    public static Wallet Wallet
    {
        get { EnsureLoaded(); return sharedWallet; }
    }

    public static CasinoSaveData Data
    {
        get { EnsureLoaded(); return data; }
    }

    public static int Money => Wallet.Money;

    // Ścieżka do pliku zapisu w folderze gry (Application.persistentDataPath działa na PC, Steam Decku i w edytorze)
    public static string GetSavePath(string slot = DefaultSlot)
    {
        string safeSlot = string.IsNullOrWhiteSpace(slot) ? DefaultSlot : slot.Trim();
        string baseDir = Application.persistentDataPath;
        if (string.IsNullOrEmpty(baseDir)) baseDir = ".";
        return Path.Combine(baseDir, safeSlot + ".json");
    }

    public static bool HasSave(string slot = DefaultSlot)
    {
        try { return File.Exists(GetSavePath(slot)); }
        catch { return false; }
    }

    // Wczytuje zapis tylko raz na start (chyba że wywołasz Load ręcznie)
    public static void EnsureLoaded(string slot = DefaultSlot)
    {
        if (loaded) return;
        loaded = true;
        if (!Load(slot))
        {
            data = new CasinoSaveData { playerMoney = DefaultStartMoney };
            sharedWallet.SetMoney(data.playerMoney);
        }
    }

    // Ustawia kasę Kajtka i od razu zapisuje na dysku, żeby nie zginęła po zmianie sceny lub wyjściu
    public static void SetMoney(int amount, bool saveNow = true, string slot = DefaultSlot)
    {
        EnsureLoaded(slot);
        int clamped = Math.Max(0, amount);
        sharedWallet.SetMoney(clamped);
        data.playerMoney = clamped;
        if (saveNow) Save(slot);
    }

    public static void Save(string slot = DefaultSlot)
    {
        EnsureLoaded(slot);
        data.playerMoney = sharedWallet.Money;
        try
        {
            string path = GetSavePath(slot);
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonUtility.ToJson(data, true));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Nie udało się zapisać gry: {e.Message}");
        }
    }

    public static bool Load(string slot = DefaultSlot)
    {
        loaded = true;
        try
        {
            string path = GetSavePath(slot);
            if (!File.Exists(path)) return false;
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return false;

            var parsed = JsonUtility.FromJson<CasinoSaveData>(json);
            if (parsed == null) return false;

            data = parsed;
            sharedWallet.SetMoney(data.playerMoney);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Nie udało się wczytać zapisu: {e.Message}");
            return false;
        }
    }

    // Resetuje zapis pod "Nowa Gra" (na razie kasa na start, potem dojdzie reset dnia, zadań itp.)
    public static void NewGame(int startMoney = DefaultStartMoney, string slot = DefaultSlot)
    {
        loaded = true;
        data = new CasinoSaveData { playerMoney = Math.Max(0, startMoney) };
        sharedWallet.SetMoney(data.playerMoney);
        Save(slot);
    }
}
