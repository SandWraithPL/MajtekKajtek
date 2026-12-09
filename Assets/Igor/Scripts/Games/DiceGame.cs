using System;
using System.Collections.Generic;
using System.Linq;

public enum DiceGamePhase { Idle, Playing, Finished }

public sealed class DiceGamePlayer
{
    public string name;
    public int chips;
    public int score;
    public bool isHuman;
    public bool inMatch;
    public int bankTarget; // Od ilu punktów w turze bot kończy rzucanie i zapisuje wynik

    public DiceGamePlayer(string name, int chips, bool isHuman = false, int bankTarget = 450)
    {
        this.name = name;
        this.chips = chips;
        this.isHuman = isHuman;
        this.bankTarget = bankTarget;
    }
}

// Gra w kości "Tysiąc" (5 kości, wpisowe 50$, minimum 350 pkt do zapisu w turze, gra do 1000 pkt)
public class DiceGame
{
    public const int Ante = 50;
    public const int TurnBankMinimum = 350;
    public const int WinningScore = 1000;

    public float aiActionDelay = CasinoGameTiming.ActionPause;
    public float aiSelectionDelay = CasinoGameTiming.SelectionDisplay;
    public float bustDisplayDuration = CasinoGameTiming.ResultDisplay;

    public readonly List<DiceGamePlayer> players;
    public readonly List<int> dice = new List<int>();
    public readonly HashSet<int> selectedDice = new HashSet<int>();

    public DiceGamePhase phase = DiceGamePhase.Idle;
    public int pot;
    public int turnPoints;
    public bool rolled;
    public int currentPlayerIndex;
    public string message = "Wpisz się do gry, aby rozpocząć partię.";
    public DiceGamePlayer winner;
    public bool bustPending;

    private readonly Random random = new Random();
    private float aiTimer, bustTimer;
    private int firstPlayerIndex = -1;
    private bool aiKeepPending;

    public DiceGamePlayer CurrentPlayer =>
        currentPlayerIndex >= 0 && currentPlayerIndex < players.Count ? players[currentPlayerIndex] : null;
    public bool CanStartMatch => phase == DiceGamePhase.Idle || phase == DiceGamePhase.Finished;

    public DiceGame(IEnumerable<DiceGamePlayer> players)
    {
        this.players = new List<DiceGamePlayer>(players);
    }

    public bool StartMatch()
    {
        if (!CanStartMatch) return false;
        var eligible = players.Where(p => p.chips >= Ante).ToList();
        if (eligible.Count(p => p.isHuman) == 0) { message = $"Nie stać cię na wpisowe {Ante}$."; return false; }
        if (eligible.Count < 2) { message = $"Do partii potrzeba co najmniej dwóch osób ze stawką {Ante}$."; return false; }

        pot = 0;
        winner = null;
        foreach (var p in players)
        {
            p.score = 0;
            p.inMatch = eligible.Contains(p);
            if (!p.inMatch) continue;
            p.chips -= Ante;
            pot += Ante;
        }

        firstPlayerIndex = (firstPlayerIndex + 1) % players.Count;
        currentPlayerIndex = FindNextPlayer(firstPlayerIndex, includeCurrent: true);
        phase = DiceGamePhase.Playing;
        BeginTurn();
        message = $"Partia rozpoczęta. Pula: {pot}$. Pierwszy rzuca {CurrentPlayer.name}.";
        return true;
    }

    public void Tick(float deltaTime)
    {
        if (phase != DiceGamePhase.Playing) return;

        // Przy pustym rzucie chwilę pokazujemy czerwone kości zanim przejdzie tura
        if (bustPending)
        {
            bustTimer += deltaTime;
            if (bustTimer >= bustDisplayDuration) { bustPending = false; EndTurn(); }
            return;
        }

        if (CurrentPlayer == null || CurrentPlayer.isHuman) return;

        aiTimer += deltaTime;
        var player = CurrentPlayer;

        // Tura bota: rzut -> wybór punktujących kości -> odłożenie -> zapis albo kolejny rzut
        if (rolled)
        {
            if (aiKeepPending)
            {
                if (aiTimer < aiSelectionDelay) return;
                aiTimer = 0f;
                aiKeepPending = false;
                KeepSelectedDice();
                return;
            }

            if (aiTimer < aiActionDelay) return;
            aiTimer = 0f;
            var best = BestScoringSelection();
            foreach (int idx in best) selectedDice.Add(idx);
            aiKeepPending = true;
            message = $"{player.name} wybiera {best.Count} kości do zachowania.";
            return;
        }

        if (aiTimer < aiActionDelay) return;
        aiTimer = 0f;

        int target = player.score >= 700 ? 350 : player.bankTarget;
        if (turnPoints >= TurnBankMinimum && (turnPoints >= target || player.score + turnPoints >= WinningScore))
            BankTurn(player);
        else
            RollDice(player);
    }

    public bool RollDice(DiceGamePlayer player)
    {
        if (phase != DiceGamePhase.Playing || player != CurrentPlayer || rolled) return false;

        // Jak odłożymy wszystkie kości ("gorące kości"), to w kolejnym rzucie znowu rzucamy 5 kośćmi
        if (dice.Count == 0)
            for (int i = 0; i < 5; i++) dice.Add(0);

        selectedDice.Clear();
        var rolledCounts = new int[7];
        for (int i = 0; i < dice.Count; i++)
        {
            int face = CasinoLuckBoost.RollDie(random, f => f == 1 || f == 5 || rolledCounts[f] >= 2, player.isHuman);
            dice[i] = face;
            rolledCounts[face]++;
        }
        rolled = true;

        if (BestScoringSelection().Count == 0)
        {
            message = $"{player.name} nie wyrzuca punktów i traci {turnPoints} pkt.";
            bustPending = true;
            bustTimer = 0f;
            return true;
        }

        message = $"{player.name} rzuca. Wybierz punktujące kości.";
        return true;
    }

    public bool ToggleDie(int index)
    {
        if (phase != DiceGamePhase.Playing || CurrentPlayer == null || !CurrentPlayer.isHuman
            || !rolled || bustPending || index < 0 || index >= dice.Count)
            return false;

        if (!selectedDice.Add(index)) selectedDice.Remove(index);
        return true;
    }

    public int SelectedScore() => ScoreDice(selectedDice.Where(i => i >= 0 && i < dice.Count).Select(i => dice[i]).ToList());

    public bool KeepSelectedDice()
    {
        if (phase != DiceGamePhase.Playing || !rolled || bustPending || selectedDice.Count == 0) return false;

        var indices = selectedDice.OrderByDescending(i => i).ToList();
        int score = ScoreDice(indices.Select(i => dice[i]).ToList());
        if (score == 0) { message = "Ten zestaw nie punktuje."; return false; }

        foreach (int idx in indices) dice.RemoveAt(idx);
        selectedDice.Clear();
        rolled = false;
        turnPoints += score;
        message = $"{CurrentPlayer.name} zachowuje {score} pkt. Tura: {turnPoints} pkt.";
        return true;
    }

    public bool CanBankWithSelection(DiceGamePlayer player)
    {
        if (phase != DiceGamePhase.Playing || player != CurrentPlayer || bustPending) return false;
        if (!rolled) return turnPoints >= TurnBankMinimum;
        int sel = SelectedScore();
        return sel > 0 && turnPoints + sel >= TurnBankMinimum;
    }

    // Zapisuje punkty jednym kliknięciem nawet prosto po zaznaczeniu kości
    public bool KeepAndBankTurn(DiceGamePlayer player)
    {
        if (!CanBankWithSelection(player)) return false;
        if (rolled && !KeepSelectedDice()) return false;
        return BankTurn(player);
    }

    public bool BankTurn(DiceGamePlayer player)
    {
        if (phase != DiceGamePhase.Playing || player != CurrentPlayer || rolled || turnPoints < TurnBankMinimum)
            return false;

        player.score += turnPoints;
        if (player.score >= WinningScore)
        {
            winner = player;
            winner.chips += pot;
            phase = DiceGamePhase.Finished;
            message = $"{winner.name} wygrywa partię i pulę {pot}$!";
            return true;
        }

        EndTurn();
        return true;
    }

    // Liczy punkty za zestaw kości: 1=100, 5=50, trójka jedynek=1000, trójka N=N*100 (4 lub 5 takich samych mnoży wynik)
    public static int ScoreDice(IList<int> values)
    {
        if (values == null || values.Count == 0) return 0;

        var counts = new int[7];
        foreach (int v in values)
        {
            if (v < 1 || v > 6) return 0;
            counts[v]++;
        }

        int score = 0;
        for (int face = 1; face <= 6; face++)
        {
            int count = counts[face];
            if (count >= 3) score += (face == 1 ? 1000 : face * 100) * (count - 2);
            else if (face == 1) score += count * 100;
            else if (face == 5) score += count * 50;
            else if (count > 0) return 0; // Jakakolwiek niepunktująca kość w zaznaczeniu zeruje zestaw
        }
        return score;
    }

    private List<int> BestScoringSelection()
    {
        int bestScore = 0, bestCount = int.MaxValue;
        var best = new List<int>();
        int masks = 1 << dice.Count;

        for (int mask = 1; mask < masks; mask++)
        {
            var values = new List<int>();
            var indices = new List<int>();
            for (int i = 0; i < dice.Count; i++)
                if ((mask & (1 << i)) != 0) { values.Add(dice[i]); indices.Add(i); }

            int score = ScoreDice(values);
            if (score > bestScore || (score == bestScore && score > 0 && indices.Count < bestCount))
            {
                bestScore = score;
                bestCount = indices.Count;
                best = indices;
            }
        }
        return best;
    }

    private void EndTurn()
    {
        currentPlayerIndex = FindNextPlayer(currentPlayerIndex, includeCurrent: false);
        BeginTurn();
    }

    private void BeginTurn()
    {
        aiTimer = bustTimer = 0f;
        aiKeepPending = rolled = bustPending = false;
        dice.Clear();
        selectedDice.Clear();
        turnPoints = 0;
    }

    private int FindNextPlayer(int start, bool includeCurrent)
    {
        int offset = includeCurrent ? 0 : 1;
        for (int step = 0; step < players.Count; step++)
        {
            int idx = (start + offset + step) % players.Count;
            if (players[idx].inMatch) return idx;
        }
        return -1;
    }
}
