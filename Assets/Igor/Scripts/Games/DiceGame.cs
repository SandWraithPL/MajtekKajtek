using System;
using System.Collections.Generic;
using System.Linq;

public enum DiceGamePhase
{
    Idle,
    Playing,
    Finished
}

public sealed class DiceGamePlayer
{
    public string name;
    public int chips;
    public int score;
    public bool isHuman;
    public bool inMatch;
    public int bankTarget;

    public DiceGamePlayer(string name, int chips, bool isHuman = false, int bankTarget = 450)
    {
        this.name = name;
        this.chips = chips;
        this.isHuman = isHuman;
        this.bankTarget = bankTarget;
    }
}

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
    private float aiTimer;
    private float bustTimer;
    private int firstPlayerIndex = -1;
    private bool aiKeepPending;

    public DiceGamePlayer CurrentPlayer =>
        players.Count == 0 || currentPlayerIndex < 0 || currentPlayerIndex >= players.Count
            ? null
            : players[currentPlayerIndex];

    public bool CanStartMatch => phase == DiceGamePhase.Idle || phase == DiceGamePhase.Finished;

    public DiceGame(IEnumerable<DiceGamePlayer> players)
    {
        this.players = new List<DiceGamePlayer>(players);
    }

    public bool StartMatch()
    {
        if (!CanStartMatch) return false;

        var eligible = players.Where(p => p.chips >= Ante).ToList();
        if (eligible.Count(p => p.isHuman) == 0)
        {
            message = $"Nie stać cię na wpisowe {Ante}$.";
            return false;
        }

        if (eligible.Count < 2)
        {
            message = $"Do partii potrzeba co najmniej dwóch osób ze stawką {Ante}$.";
            return false;
        }

        pot = 0;
        winner = null;
        bustPending = false;
        bustTimer = 0f;
        aiTimer = 0f;
        dice.Clear();
        selectedDice.Clear();
        rolled = false;
        turnPoints = 0;

        foreach (var player in players)
        {
            player.score = 0;
            player.inMatch = eligible.Contains(player);
            if (!player.inMatch) continue;
            player.chips -= Ante;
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
        if (phase != DiceGamePhase.Playing)
            return;

        if (bustPending)
        {
            bustTimer += deltaTime;
            if (bustTimer >= bustDisplayDuration)
            {
                bustPending = false;
                EndTurn();
            }
            return;
        }

        if (CurrentPlayer == null || CurrentPlayer.isHuman)
            return;

        aiTimer += deltaTime;

        var player = CurrentPlayer;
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
            foreach (int index in best)
                selectedDice.Add(index);
            aiKeepPending = true;
            message = $"{player.name} wybiera {best.Count} kości do zachowania.";
            return;
        }

        if (aiTimer < aiActionDelay) return;
        aiTimer = 0f;

        int bankTarget = player.score >= 700 ? 350 : player.bankTarget;
        if (turnPoints >= TurnBankMinimum &&
            (turnPoints >= bankTarget || player.score + turnPoints >= WinningScore))
        {
            BankTurn(player);
            return;
        }

        RollDice(player);
    }

    public bool RollDice(DiceGamePlayer player)
    {
        if (phase != DiceGamePhase.Playing || player != CurrentPlayer || rolled)
            return false;

        if (dice.Count == 0)
        {
            for (int i = 0; i < 5; i++)
                dice.Add(0);
        }

        selectedDice.Clear();
        for (int i = 0; i < dice.Count; i++)
            dice[i] = random.Next(1, 7);
        rolled = true;

        if (BestScoringSelection().Count == 0)
        {
            message = $"{player.name} nie wyrzuca punktów i traci {turnPoints} pkt z tej tury.";
            bustPending = true;
            bustTimer = 0f;
            return true;
        }

        message = $"{player.name} rzuca. Wybierz punktujące kości.";
        return true;
    }

    public bool ToggleDie(int index)
    {
        if (phase != DiceGamePhase.Playing || CurrentPlayer == null || !CurrentPlayer.isHuman ||
            !rolled || bustPending || index < 0 || index >= dice.Count)
            return false;

        if (!selectedDice.Add(index))
            selectedDice.Remove(index);
        return true;
    }

    public int SelectedScore()
    {
        var values = new List<int>();
        foreach (int index in selectedDice)
            if (index >= 0 && index < dice.Count)
                values.Add(dice[index]);
        return ScoreDice(values);
    }

    public bool KeepSelectedDice()
    {
        if (phase != DiceGamePhase.Playing || !rolled || bustPending || selectedDice.Count == 0)
            return false;

        var indices = selectedDice.OrderByDescending(i => i).ToList();
        var values = indices.Select(i => dice[i]).ToList();
        int score = ScoreDice(values);
        if (score == 0)
        {
            message = "Ten zestaw nie punktuje. Wybierz jedynki, piątki lub co najmniej trójkę.";
            return false;
        }

        foreach (int index in indices)
            dice.RemoveAt(index);

        selectedDice.Clear();
        rolled = false;
        turnPoints += score;
        message = $"{CurrentPlayer.name} zachowuje {score} pkt. Wynik tury: {turnPoints} pkt.";
        if (dice.Count == 0)
            message += " Gorące kości - następny rzut wszystkimi pięcioma!";
        return true;
    }

    public bool BankTurn(DiceGamePlayer player)
    {
        if (phase != DiceGamePhase.Playing || player != CurrentPlayer || rolled ||
            turnPoints < TurnBankMinimum)
            return false;

        player.score += turnPoints;
        message = $"{player.name} zapisuje {turnPoints} pkt. Łącznie: {player.score} pkt.";
        if (player.score >= WinningScore)
        {
            winner = player;
            winner.chips += pot;
            phase = DiceGamePhase.Finished;
            message = $"{winner.name} wygrywa partię i zgarnia pulę {pot}$!";
            return true;
        }

        EndTurn();
        return true;
    }

    public static int ScoreDice(IList<int> values)
    {
        if (values == null || values.Count == 0) return 0;

        var counts = new int[7];
        foreach (int value in values)
        {
            if (value < 1 || value > 6) return 0;
            counts[value]++;
        }

        int score = 0;
        for (int face = 1; face <= 6; face++)
        {
            int count = counts[face];
            if (count >= 3)
            {
                int baseScore = face == 1 ? 1000 : face * 100;
                int multiplier = count == 3 ? 1 : count - 2;
                score += baseScore * multiplier;
            }
            else if (face == 1)
                score += count * 100;
            else if (face == 5)
                score += count * 50;
            else if (count > 0)
                return 0;
        }

        return score;
    }

    private List<int> BestScoringSelection()
    {
        int bestScore = 0;
        int bestCount = int.MaxValue;
        var best = new List<int>();
        int combinations = 1 << dice.Count;

        for (int mask = 1; mask < combinations; mask++)
        {
            var values = new List<int>();
            var indices = new List<int>();
            for (int i = 0; i < dice.Count; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                values.Add(dice[i]);
                indices.Add(i);
            }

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
        rolled = false;
        bustPending = false;
        bustTimer = 0f;
        dice.Clear();
        selectedDice.Clear();
        turnPoints = 0;
        currentPlayerIndex = FindNextPlayer(currentPlayerIndex, includeCurrent: false);
        BeginTurn();
        if (phase == DiceGamePhase.Playing)
            message += $" Teraz rzuca {CurrentPlayer.name}.";
    }

    private void BeginTurn()
    {
        aiTimer = 0f;
        aiKeepPending = false;
        dice.Clear();
        selectedDice.Clear();
        turnPoints = 0;
        rolled = false;
        bustPending = false;
        bustTimer = 0f;
    }

    private int FindNextPlayer(int startIndex, bool includeCurrent)
    {
        int offset = includeCurrent ? 0 : 1;
        for (int step = 0; step < players.Count; step++)
        {
            int index = (startIndex + offset + step) % players.Count;
            if (players[index].inMatch)
                return index;
        }
        return -1;
    }
}
