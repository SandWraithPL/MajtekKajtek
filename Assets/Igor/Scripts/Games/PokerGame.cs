using System.Collections.Generic;
using System.Linq;

public enum PokerPhase
{
    Idle,
    FirstBetting,
    Draw,
    SecondBetting,
    Showdown,
    Finished
}

public class PokerGame
{
    public List<PokerPlayer> players = new List<PokerPlayer>();
    public int pot;
    public int currentBet;
    public int bigBlind = 10;
    public int smallBlind = 5;
    public int dealerIndex;
    public PokerPhase phase = PokerPhase.Idle;
    public int currentPlayerIndex;
    public List<string> log = new List<string>();

    // Rake - prowizja kasyna (5%)
    public float rakePercent = 0.05f;
    public int lastRake;

    private Deck deck;
    private readonly HashSet<PokerPlayer> actedThisStreet = new HashSet<PokerPlayer>();

    public float drawAnimationDelay = 0.25f;
    private float drawTimer;
    private PokerPlayer animatingPlayer;
    private List<Card> cardsToAdd = new List<Card>();
    private List<int> indicesToRemove = new List<int>();
    private bool animating;

    public PokerPlayer ActivePlayer => players[currentPlayerIndex];
    public bool CanStartHand => phase == PokerPhase.Idle || phase == PokerPhase.Finished;

    public bool WaitingForDiscard(PokerPlayer p)
    {
        return phase == PokerPhase.Draw && !p.folded && !p.allIn && !p.hasDiscarded
               && !animating && p is HumanPokerPlayer;
    }

    public bool IsAnimating => animating;

    public void StartNewHand()
    {
        deck = new Deck();
        pot = 0;
        currentBet = 0;
        currentPlayerIndex = 0;
        lastRake = 0;
        actedThisStreet.Clear();
        log.Clear();
        animating = false;
        animatingPlayer = null;
        cardsToAdd.Clear();
        indicesToRemove.Clear();

        dealerIndex = (dealerIndex + 1) % players.Count;
        for (int i = 0; i < players.Count; i++)
            players[i].ResetForHand();

        players[dealerIndex].isDealer = true;
        int sb = (dealerIndex + 1) % players.Count;
        int bb = (dealerIndex + 2) % players.Count;
        players[sb].isSmallBlind = true;
        players[bb].isBigBlind = true;

        PostBlind(players[sb], smallBlind);
        PostBlind(players[bb], bigBlind);
        currentBet = bigBlind;

        for (int r = 0; r < 5; r++)
            foreach (var p in players)
                p.hand.Add(deck.Draw());

        phase = PokerPhase.FirstBetting;
        currentPlayerIndex = (bb + 1) % players.Count;
        SkipFoldedAndAllIn();
    }

    private void PostBlind(PokerPlayer p, int amount)
    {
        int actual = System.Math.Min(amount, p.chips);
        p.chips -= actual;
        p.currentBet += actual;
        p.totalBetThisHand += actual;
        pot += actual;
        if (p.chips == 0) p.allIn = true;
    }

    public void Tick(float deltaTime)
    {
        if (animating)
        {
            AnimateDrawStep(deltaTime);
            return;
        }

        if (phase == PokerPhase.Idle || phase == PokerPhase.Finished || phase == PokerPhase.Showdown)
            return;

        var active = players.Where(p => !p.folded).ToList();
        if (active.Count == 1)
        {
            AwardPot(active[0]);
            return;
        }

        if (phase == PokerPhase.FirstBetting || phase == PokerPhase.SecondBetting)
        {
            if (AllBetsEqual() && EveryoneActed())
            {
                if (phase == PokerPhase.FirstBetting) StartDrawPhase();
                else Showdown();
                return;
            }

            var p = ActivePlayer;
            if (p is HumanPokerPlayer) return;
            int toCall = currentBet - p.currentBet;
            int action = p.DecideAction(this, toCall);
            ApplyAction(p, action, toCall);
        }
        else if (phase == PokerPhase.Draw)
        {
            var p = ActivePlayer;
            if (p.folded || p.allIn || p.hasDiscarded)
            {
                NextPlayerInDraw();
                return;
            }

            if (p is HumanPokerPlayer) return;

            var toDiscard = p.DecideDiscard(this);
            BeginAnimatedDraw(p, toDiscard);
        }
    }

    public void ApplyAction(PokerPlayer p, int action, int toCall)
    {
        if (action < 0)
        {
            p.folded = true;
            AddLog($"{p.name} pasuje.");
        }
        else if (action == toCall || action == 0)
        {
            if (toCall > 0)
            {
                int actual = System.Math.Min(toCall, p.chips);
                p.chips -= actual;
                p.currentBet += actual;
                p.totalBetThisHand += actual;
                pot += actual;
                if (p.chips == 0) p.allIn = true;
                AddLog($"{p.name} sprawdza ({actual}$).");
            }
            else AddLog($"{p.name} czeka.");
        }
        else
        {
            int add = action - p.currentBet;
            int actual = System.Math.Min(add, p.chips);
            p.chips -= actual;
            p.currentBet += actual;
            p.totalBetThisHand += actual;
            pot += actual;
            currentBet = System.Math.Max(currentBet, p.currentBet);
            if (p.chips == 0) p.allIn = true;
            AddLog($"{p.name} podbija do {p.currentBet}$.");
            actedThisStreet.Clear();
        }

        actedThisStreet.Add(p);
        NextPlayer();
    }

    public void PerformDiscard(PokerPlayer p, List<int> indices)
    {
        if (phase != PokerPhase.Draw || p.hasDiscarded || p.folded) return;
        BeginAnimatedDraw(p, indices);
    }

    private void BeginAnimatedDraw(PokerPlayer p, List<int> indices)
    {
        if (indices.Count > 4) indices = indices.GetRange(0, 4);

        animating = true;
        animatingPlayer = p;
        indicesToRemove = new List<int>(indices);
        indicesToRemove.Sort((a, b) => b.CompareTo(a));

        cardsToAdd.Clear();
        for (int i = 0; i < indices.Count; i++)
            cardsToAdd.Add(deck.Draw());

        p.hasDiscarded = true;
        drawTimer = 0f;
        AddLog($"{p.name} wymienia {indices.Count} kart.");
    }

    private void AnimateDrawStep(float deltaTime)
    {
        drawTimer += deltaTime;
        if (drawTimer < drawAnimationDelay) return;
        drawTimer = 0f;

        if (indicesToRemove.Count > 0)
        {
            int idx = indicesToRemove[0];
            indicesToRemove.RemoveAt(0);
            if (idx >= 0 && idx < animatingPlayer.hand.Count)
                animatingPlayer.hand.RemoveAt(idx);
            return;
        }

        if (cardsToAdd.Count > 0)
        {
            animatingPlayer.hand.Add(cardsToAdd[0]);
            cardsToAdd.RemoveAt(0);
            return;
        }

        animating = false;
        animatingPlayer = null;
        NextPlayerInDraw();
    }

    private void NextPlayerInDraw()
    {
        currentPlayerIndex = (currentPlayerIndex + 1) % players.Count;
        int guard = 0;
        while (players[currentPlayerIndex].folded || players[currentPlayerIndex].allIn
               || players[currentPlayerIndex].hasDiscarded)
        {
            currentPlayerIndex = (currentPlayerIndex + 1) % players.Count;
            guard++;
            if (guard > players.Count * 2) break;
        }

        if (players.All(p => p.folded || p.allIn || p.hasDiscarded))
            StartSecondBetting();
    }

    private void StartDrawPhase()
    {
        phase = PokerPhase.Draw;
        currentPlayerIndex = (dealerIndex + 1) % players.Count;
        foreach (var p in players)
        {
            p.hasDiscarded = false;
            p.cardsToDiscard.Clear();
        }
    }

    private void StartSecondBetting()
    {
        phase = PokerPhase.SecondBetting;
        foreach (var p in players) p.ResetForStreet();
        actedThisStreet.Clear();
        currentBet = 0;
        currentPlayerIndex = (dealerIndex + 1) % players.Count;
        SkipFoldedAndAllIn();
    }

    private void NextPlayer()
    {
        currentPlayerIndex = (currentPlayerIndex + 1) % players.Count;
        SkipFoldedAndAllIn();
    }

    private void SkipFoldedAndAllIn()
    {
        int guard = 0;
        while ((ActivePlayer.folded || ActivePlayer.allIn) && guard < players.Count * 2)
        {
            currentPlayerIndex = (currentPlayerIndex + 1) % players.Count;
            guard++;
        }
    }

    private bool AllBetsEqual()
    {
        var active = players.Where(p => !p.folded && !p.allIn).ToList();
        if (active.Count == 0) return true;
        return active.All(p => p.currentBet == currentBet);
    }

    private bool EveryoneActed()
    {
        foreach (var player in players)
            if (!player.folded && !player.allIn && !actedThisStreet.Contains(player))
                return false;
        return true;
    }

    private void Showdown()
    {
        phase = PokerPhase.Showdown;
        var active = players.Where(p => !p.folded).ToList();
        PokerHand best = null;
        PokerPlayer winner = null;

        foreach (var p in active)
        {
            var handEval = PokerHand.Evaluate(p.hand);
            AddLog($"{p.name}: {string.Join(" ", p.hand)} -> {handEval.Name()}");
            if (best == null || PokerHand.Compare(handEval, best) > 0)
            {
                best = handEval;
                winner = p;
            }
        }

        if (winner != null)
        {
            // RAKE - kasyno pobiera 5% puli
            int rake = (int)(pot * rakePercent);
            lastRake = rake;
            int payout = pot - rake;

            winner.chips += payout;
            AddLog($"Kasyno pobiera rake {rake}$ ({rakePercent*100}%).");
            AddLog($"{winner.name} wygrywa {payout}$ z ukladem {best.Name()}.");
        }
        pot = 0;
        phase = PokerPhase.Finished;
    }

    private void AwardPot(PokerPlayer winner)
    {
        int rake = (int)(pot * rakePercent);
        lastRake = rake;
        int payout = pot - rake;

        winner.chips += payout;
        AddLog($"Wszyscy spasowali. Kasyno pobiera rake {rake}$. {winner.name} wygrywa {payout}$.");
        pot = 0;
        phase = PokerPhase.Finished;
    }

    private void AddLog(string s) { log.Add(s); if (log.Count > 30) log.RemoveAt(0); }
}