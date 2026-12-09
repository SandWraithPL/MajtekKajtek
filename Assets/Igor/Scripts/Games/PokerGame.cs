using System.Collections.Generic;
using System.Linq;

public enum PokerPhase
{
    Idle,
    Dealing,
    FirstBetting,
    Draw,
    SecondBetting,
    Showdown,
    Finished
}

public class PokerGame
{
    private sealed class SidePot
    {
        public int amount;
        public List<PokerPlayer> eligible;
    }

    public List<PokerPlayer> players = new List<PokerPlayer>();
    public int pot;
    public int currentBet;
    public int bigBlind = 10;
    public int smallBlind = 5;
    public int dealerIndex;
    public PokerPhase phase = PokerPhase.Idle;
    public int currentPlayerIndex;
    public List<string> log = new List<string>();
    public readonly Dictionary<PokerPlayer, int> lastPayouts = new Dictionary<PokerPlayer, int>();

    // Rake - prowizja kasyna (5%)
    public float rakePercent = 0.05f;
    public int lastRake;

    private Deck deck;
    private readonly Queue<PokerPlayer> dealQueue = new Queue<PokerPlayer>();
    private float dealTimer;
    private int firstPlayerToAct;
    private readonly HashSet<PokerPlayer> actedThisStreet = new HashSet<PokerPlayer>();

    public float drawAnimationDelay = 0.25f;
    private float drawTimer;
    private PokerPlayer animatingPlayer;
    private List<Card> cardsToAdd = new List<Card>();
    private List<int> indicesToRemove = new List<int>();
    private bool animating;

    public PokerPlayer ActivePlayer =>
        currentPlayerIndex >= 0 && currentPlayerIndex < players.Count ? players[currentPlayerIndex] : null;
    public bool CanStartHand => phase == PokerPhase.Idle || phase == PokerPhase.Finished;

    public bool WaitingForDiscard(PokerPlayer p)
    {
        return phase == PokerPhase.Draw && !p.folded && !p.allIn && !p.hasDiscarded
               && !animating && p is HumanPokerPlayer;
    }

    public bool IsAnimating => animating;

    public void StartNewHand()
    {
        var fundedPlayers = players.Where(p => p.chips > 0).ToList();
        if (fundedPlayers.Count < 2)
        {
            phase = PokerPhase.Finished;
            log.Clear();
            AddLog("Do gry potrzeba co najmniej dwóch graczy z żetonami.");
            return;
        }

        deck = new Deck();
        pot = 0;
        currentBet = 0;
        currentPlayerIndex = 0;
        lastRake = 0;
        lastPayouts.Clear();
        actedThisStreet.Clear();
        log.Clear();
        animating = false;
        animatingPlayer = null;
        cardsToAdd.Clear();
        indicesToRemove.Clear();
        dealQueue.Clear();
        dealTimer = 0f;

        dealerIndex = NextFundedPlayerIndex(dealerIndex);
        for (int i = 0; i < players.Count; i++)
        {
            players[i].ResetForHand();
            if (players[i].chips == 0)
                players[i].folded = true;
        }

        players[dealerIndex].isDealer = true;
        int sb = fundedPlayers.Count == 2 ? dealerIndex : NextFundedPlayerIndex(dealerIndex);
        int bb = NextFundedPlayerIndex(sb);
        firstPlayerToAct = fundedPlayers.Count == 2 ? dealerIndex : NextFundedPlayerIndex(bb);
        players[sb].isSmallBlind = true;
        players[bb].isBigBlind = true;

        PostBlind(players[sb], smallBlind);
        PostBlind(players[bb], bigBlind);
        currentBet = bigBlind;

        for (int r = 0; r < 5; r++)
            foreach (var p in fundedPlayers)
                dealQueue.Enqueue(p);

        currentPlayerIndex = firstPlayerToAct;
        phase = PokerPhase.Dealing;
    }

    private int NextFundedPlayerIndex(int fromIndex)
    {
        for (int step = 1; step <= players.Count; step++)
        {
            int index = (fromIndex + step) % players.Count;
            if (players[index].chips > 0)
                return index;
        }
        return -1;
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
        if (phase == PokerPhase.Dealing)
        {
            AnimateDealStep(deltaTime);
            return;
        }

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

    private void AnimateDealStep(float deltaTime)
    {
        dealTimer += deltaTime;
        if (dealTimer < drawAnimationDelay) return;
        dealTimer = 0f;

        if (dealQueue.Count > 0)
        {
            PokerPlayer player = dealQueue.Dequeue();
            player.hand.Add(DrawForPlayer(player,
                candidate => IsFavorableStartingCard(player.hand, candidate)));
            return;
        }

        phase = PokerPhase.FirstBetting;
        currentPlayerIndex = firstPlayerToAct;
        SkipFoldedAndAllIn();
        AddLog("Pierwsza licytacja.");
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
        p.cardsToDiscard.Clear();
        p.cardsToDiscard.AddRange(indicesToRemove);

        cardsToAdd.Clear();
        for (int i = 0; i < indicesToRemove.Count; i++)
        {
            int discardIndex = indicesToRemove[i];
            cardsToAdd.Add(DrawForPlayer(p,
                candidate => IsFavorableReplacement(p.hand, discardIndex, candidate)));
        }

        p.hasDiscarded = true;
        drawTimer = 0f;
        AddLog($"{p.name} wymienia {indices.Count} kart.");
    }

    private Card DrawForPlayer(PokerPlayer player, System.Func<Card, bool> isFavorable)
    {
        if (!(player is HumanPokerPlayer))
            return deck.Draw();

        return CasinoLuckBoost.Draw(deck, isFavorable);
    }

    private bool IsFavorableStartingCard(List<Card> hand, Card candidate)
    {
        if (candidate.rank >= Rank.Jack)
            return true;

        return hand.Any(card => card.rank == candidate.rank);
    }

    private bool IsFavorableReplacement(List<Card> hand, int discardIndex, Card candidate)
    {
        if (discardIndex < 0 || discardIndex >= hand.Count)
            return false;

        var candidateHand = new List<Card>(hand);
        candidateHand[discardIndex] = candidate;
        return PokerHand.Compare(PokerHand.Evaluate(candidateHand), PokerHand.Evaluate(hand)) > 0;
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
            animatingPlayer.cardsToDiscard.Remove(idx);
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
        animatingPlayer.cardsToDiscard.Clear();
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
        var evaluated = new Dictionary<PokerPlayer, PokerHand>();
        var sidePots = new List<SidePot>();
        lastPayouts.Clear();

        foreach (var p in active)
        {
            var handEval = PokerHand.Evaluate(p.hand);
            AddLog($"{p.name}: {string.Join(" ", p.hand)} -> {handEval.Name()}");
            evaluated[p] = handEval;
        }

        int previousLevel = 0;
        var contributionLevels = players
            .Select(p => p.totalBetThisHand)
            .Where(amount => amount > 0)
            .Distinct()
            .OrderBy(amount => amount);

        foreach (int level in contributionLevels)
        {
            var contributors = players.Where(p => p.totalBetThisHand >= level).ToList();
            int sidePot = (level - previousLevel) * contributors.Count;
            previousLevel = level;

            var eligible = contributors.Where(evaluated.ContainsKey).ToList();
            if (contributors.Count == 1 && eligible.Count == 1)
            {
                contributors[0].chips += sidePot;
                contributors[0].totalBetThisHand -= sidePot;
                pot -= sidePot;
                AddLog($"{contributors[0].name} odzyskuje niepokrytą stawkę {sidePot}$.");
                continue;
            }

            if (eligible.Count == 0)
            {
                if (sidePots.Count > 0)
                    sidePots[sidePots.Count - 1].amount += sidePot;
                continue;
            }

            sidePots.Add(new SidePot { amount = sidePot, eligible = eligible });
        }

        float rakeRate = System.Math.Max(0f, System.Math.Min(1f, rakePercent));
        lastRake = (int)(pot * rakeRate);
        int rakeRemaining = lastRake;
        foreach (var sidePot in sidePots)
        {
            int sidePotRake = System.Math.Min(rakeRemaining, sidePot.amount);
            rakeRemaining -= sidePotRake;
            int payout = sidePot.amount - sidePotRake;
            PokerHand best = evaluated[sidePot.eligible[0]];
            foreach (var player in sidePot.eligible.Skip(1))
                if (PokerHand.Compare(evaluated[player], best) > 0)
                    best = evaluated[player];
            var winners = sidePot.eligible
                .Where(p => PokerHand.Compare(evaluated[p], best) == 0)
                .OrderBy(p => (players.IndexOf(p) - dealerIndex + players.Count - 1) % players.Count)
                .ToList();
            int share = payout / winners.Count;
            int remainder = payout % winners.Count;

            for (int i = 0; i < winners.Count; i++)
            {
                int winnings = share + (i < remainder ? 1 : 0);
                winners[i].chips += winnings;
                if (!lastPayouts.ContainsKey(winners[i]))
                    lastPayouts[winners[i]] = 0;
                lastPayouts[winners[i]] += winnings;
            }

            AddLog($"{string.Join(", ", winners.Select(p => p.name))} wygrywa {payout}$ z ukladem {best.Name()}.");
        }

        AddLog($"Kasyno pobiera rake {lastRake}$ ({rakePercent * 100}%).");
        pot = 0;
        phase = PokerPhase.Finished;
    }

    private void AwardPot(PokerPlayer winner)
    {
        int maxOpponentContribution = players
            .Where(p => p != winner)
            .Select(p => p.totalBetThisHand)
            .DefaultIfEmpty(0)
            .Max();
        int uncalled = System.Math.Max(0, winner.totalBetThisHand - maxOpponentContribution);
        if (uncalled > 0)
        {
            winner.chips += uncalled;
            winner.totalBetThisHand -= uncalled;
            pot -= uncalled;
        }

        float rakeRate = System.Math.Max(0f, System.Math.Min(1f, rakePercent));
        int rake = (int)(pot * rakeRate);
        lastRake = rake;
        int payout = pot - rake;

        winner.chips += payout;
        lastPayouts.Clear();
        lastPayouts[winner] = payout;
        AddLog($"Wszyscy spasowali. Kasyno pobiera rake {rake}$. {winner.name} wygrywa {payout}$.");
        pot = 0;
        phase = PokerPhase.Finished;
    }

    private void AddLog(string s) { log.Add(s); if (log.Count > 30) log.RemoveAt(0); }
}