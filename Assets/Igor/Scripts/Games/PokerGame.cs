using System;
using System.Collections.Generic;
using System.Linq;

public enum PokerPhase { Idle, Dealing, FirstBetting, Draw, SecondBetting, Showdown, Finished }

// Logika 5-kartowego Pokera dobieranego (ciemne -> rozdanie -> 1. licytacja -> wymiana -> 2. licytacja -> wyłożenie kart)
public class PokerGame
{
    private sealed class SidePot { public int amount; public List<PokerPlayer> eligible; }

    public const int MaxRaisesPerStreet = 3; // Limit podbić w jednej rundzie, żeby gra się nie zapętlała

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
    public int raisesThisStreet { get; private set; }

    public float rakePercent = 0.05f; // Prowizja kasyna 5%
    public int lastRake;
    public float actionDelay = CasinoGameTiming.ActionPause;
    public float drawAnimationDelay = CasinoGameTiming.ActionPause;

    // Ile kart leży teraz na zrzucie (muck) - rysowane jako wachlarzyk obok talii
    public int MuckCount { get; private set; }

    // Same odrzucone karty po kolei - Tester animuje ich lot na kupkę i na koniec wraca je do talii
    public readonly List<Card> muckCards = new List<Card>();

    // Postęp animacji tasowania 0..1; >0 blokuje start nowej ręki i jest tykany przez Tester
    public float ShuffleProgress { get; set; }

    private Deck deck;
    private readonly Queue<PokerPlayer> dealQueue = new Queue<PokerPlayer>();
    private readonly HashSet<PokerPlayer> actedThisStreet = new HashSet<PokerPlayer>();
    private float dealTimer, actionTimer, drawTimer;
    private int firstPlayerToAct, lastFullRaiseSize;
    private PokerPlayer animatingPlayer;
    private List<Card> cardsToAdd = new List<Card>();
    private List<int> indicesToRemove = new List<int>();
    private bool animating;

    public PokerPlayer ActivePlayer =>
        currentPlayerIndex >= 0 && currentPlayerIndex < players.Count ? players[currentPlayerIndex] : null;
    public bool CanStartHand => (phase == PokerPhase.Idle || phase == PokerPhase.Finished) && ShuffleProgress <= 0f;
    public int MinimumRaiseTo => currentBet + lastFullRaiseSize;
    public bool IsAnimating => animating;
    public bool CanRaise => raisesThisStreet < MaxRaisesPerStreet && CountBettablePlayers() > 1;
    public int CountBettablePlayers() => players.Count(p => !p.folded && !p.allIn);

    public bool CanPlayerRaise(PokerPlayer p) =>
        p != null && !p.folded && !p.allIn && CanRaise && p.chips > Math.Max(0, currentBet - p.currentBet);

    public bool WaitingForDiscard(PokerPlayer p) =>
        phase == PokerPhase.Draw && p != null && p == ActivePlayer && !p.folded
        && !p.allIn && !p.hasDiscarded && !animating && p is HumanPokerPlayer;

    // True kiedy faza się właśnie kończy (wtedy UI na 0.5s nie podświetla nikogo jako aktywnego)
    public bool IsTransitionPending =>
        phase == PokerPhase.Dealing || phase == PokerPhase.Showdown || animating
        || ((phase == PokerPhase.FirstBetting || phase == PokerPhase.SecondBetting || phase == PokerPhase.Draw)
            && (players.Count(p => !p.folded) <= 1
                || (phase == PokerPhase.Draw ? IsDrawRoundComplete() : IsBettingRoundComplete())));

    public void StartNewHand()
    {
        var funded = players.Where(p => p.chips > 0).ToList();
        if (funded.Count < 2)
        {
            phase = PokerPhase.Finished;
            log.Clear();
            AddLog("Do gry potrzeba co najmniej dwóch graczy z żetonami.");
            return;
        }

        deck = new Deck();
        pot = currentBet = raisesThisStreet = currentPlayerIndex = lastRake = 0;
        lastFullRaiseSize = bigBlind;
        lastPayouts.Clear();
        actedThisStreet.Clear();
        log.Clear();
        animating = false;
        animatingPlayer = null;
        cardsToAdd.Clear();
        indicesToRemove.Clear();
        dealQueue.Clear();
        dealTimer = actionTimer = 0f;
        MuckCount = 0;
        muckCards.Clear();

        dealerIndex = NextFundedPlayerIndex(dealerIndex);
        foreach (var p in players)
        {
            p.ResetForHand();
            if (p.chips == 0) p.folded = true;
        }

        // Ustawiamy pozycje: Dealer -> Mała ciemna -> Duża ciemna -> pierwszy gracz do ruchu
        players[dealerIndex].isDealer = true;
        int sb = funded.Count == 2 ? dealerIndex : NextFundedPlayerIndex(dealerIndex);
        int bb = NextFundedPlayerIndex(sb);
        firstPlayerToAct = funded.Count == 2 ? dealerIndex : NextFundedPlayerIndex(bb);
        players[sb].isSmallBlind = true;
        players[bb].isBigBlind = true;

        PostBlind(players[sb], smallBlind);
        PostBlind(players[bb], bigBlind);
        currentBet = bigBlind;

        for (int r = 0; r < 5; r++)
            foreach (var p in funded) dealQueue.Enqueue(p);

        currentPlayerIndex = firstPlayerToAct;
        phase = PokerPhase.Dealing;
    }

    // Główna pętla pokera z wymuszonymi przerwami 0.5s przed każdym ruchem i zmianą fazy
    public void Tick(float deltaTime)
    {
        if (phase == PokerPhase.Idle || phase == PokerPhase.Finished) return;
        if (phase == PokerPhase.Dealing) { AnimateDealStep(deltaTime); return; }
        if (animating) { AnimateDrawStep(deltaTime); return; }

        if (phase == PokerPhase.Showdown)
        {
            if (WaitPause(deltaTime)) SettleShowdown();
            return;
        }

        var active = players.Where(p => !p.folded).ToList();
        if (active.Count == 1)
        {
            if (WaitPause(deltaTime)) AwardPot(active[0]);
            return;
        }

        if (phase == PokerPhase.FirstBetting || phase == PokerPhase.SecondBetting)
        {
            if (IsBettingRoundComplete())
            {
                if (!WaitPause(deltaTime)) return;
                if (phase == PokerPhase.FirstBetting) StartDrawPhase();
                else BeginShowdown();
                return;
            }

            var p = ActivePlayer;
            // Gracz już spasował lub jest All-In - czekamy 0.5s zanim przejdziemy do następnego,
            // żeby każda zmiana aktywnego gracza miała przerwę (też gdy NPC pasują pod rząd)
            if (p == null || p.folded || p.allIn)
            {
                if (!WaitPause(deltaTime)) return;
                NextPlayer();
                return;
            }
            if (p is HumanPokerPlayer || !WaitPause(deltaTime)) return;

            int toCall = Math.Max(0, currentBet - p.currentBet);
            ApplyAction(p, p.DecideAction(this, toCall), toCall);
        }
        else if (phase == PokerPhase.Draw)
        {
            if (IsDrawRoundComplete())
            {
                if (!WaitPause(deltaTime)) return;
                if (CountBettablePlayers() <= 1) BeginShowdown();
                else StartSecondBetting();
                return;
            }

            var p = ActivePlayer;
            // To samo co w licytacji - czekamy 0.5s przed przeskoczeniem gracza który spasował lub wymienił już karty
            if (p == null || p.folded || p.allIn || p.hasDiscarded)
            {
                if (!WaitPause(deltaTime)) return;
                NextPlayerInDraw();
                return;
            }
            if (p is HumanPokerPlayer || !WaitPause(deltaTime)) return;

            BeginAnimatedDraw(p, p.DecideDiscard(this));
        }
    }

    public void ApplyAction(PokerPlayer p, int action, int toCall)
    {
        if (p == null || (phase != PokerPhase.FirstBetting && phase != PokerPhase.SecondBetting)
            || p != ActivePlayer || p.folded || p.allIn)
            return;

        toCall = Math.Max(0, currentBet - p.currentBet);
        if (action < 0)
        {
            p.folded = true;
            p.lastAction = PokerActionKind.Fold;
            p.lastActionAmount = 0;
            AddLog($"{p.name} pasuje.");
        }
        else if (action == toCall || action == 0)
        {
            ApplyCallOrCheck(p, toCall);
        }
        else
        {
            int oldBet = currentBet;
            int targetBet = Math.Min(action, p.currentBet + p.chips);
            int raiseSize = targetBet - oldBet;
            bool isAllIn = targetBet == p.currentBet + p.chips;
            bool isRaise = CanRaise && targetBet > oldBet && (raiseSize >= lastFullRaiseSize || isAllIn);

            if (!isRaise)
                ApplyCallOrCheck(p, toCall);
            else
            {
                PutChips(p, targetBet - p.currentBet);
                currentBet = targetBet;
                if (raiseSize >= lastFullRaiseSize) { lastFullRaiseSize = raiseSize; actedThisStreet.Clear(); }
                raisesThisStreet++;
                p.raisedThisStreet = true;
                p.lastAction = p.allIn ? PokerActionKind.AllIn : oldBet == 0 ? PokerActionKind.Bet : PokerActionKind.Raise;
                p.lastActionAmount = targetBet;
                AddLog($"{p.name} podbija do {p.currentBet}$.");
            }
        }

        actedThisStreet.Add(p);
        actionTimer = 0f;
        NextPlayer();
    }

    public void PerformDiscard(PokerPlayer p, List<int> indices)
    {
        if (phase != PokerPhase.Draw || p != ActivePlayer || p.hasDiscarded || p.folded || p.allIn || animating)
            return;
        BeginAnimatedDraw(p, indices);
    }

    private bool WaitPause(float deltaTime)
    {
        actionTimer += deltaTime;
        if (actionTimer < actionDelay) return false;
        actionTimer = 0f;
        return true;
    }

    private void PutChips(PokerPlayer p, int amount)
    {
        int actual = Math.Min(amount, p.chips);
        p.chips -= actual;
        p.currentBet += actual;
        p.totalBetThisHand += actual;
        pot += actual;
        if (p.chips == 0) p.allIn = true;
    }

    private void PostBlind(PokerPlayer p, int amount)
    {
        PutChips(p, amount);
        p.lastAction = p.isSmallBlind ? PokerActionKind.SmallBlind : PokerActionKind.BigBlind;
        p.lastActionAmount = p.currentBet;
    }

    private void ApplyCallOrCheck(PokerPlayer p, int toCall)
    {
        if (toCall > 0)
        {
            int before = p.currentBet;
            PutChips(p, toCall);
            p.lastAction = p.allIn ? PokerActionKind.AllIn : PokerActionKind.Call;
            p.lastActionAmount = p.currentBet - before;
            AddLog($"{p.name} sprawdza ({p.lastActionAmount}$).");
        }
        else
        {
            p.lastAction = PokerActionKind.Check;
            p.lastActionAmount = 0;
            AddLog($"{p.name} czeka.");
        }
    }

    private void AnimateDealStep(float deltaTime)
    {
        dealTimer += deltaTime;
        if (dealTimer < drawAnimationDelay) return;
        dealTimer = 0f;

        if (dealQueue.Count > 0)
        {
            var player = dealQueue.Dequeue();
            player.hand.Add(DrawForPlayer(player, c => c.rank >= Rank.Jack || player.hand.Any(h => h.rank == c.rank)));
            return;
        }

        phase = PokerPhase.FirstBetting;
        currentPlayerIndex = firstPlayerToAct;
        SkipFoldedAndAllIn();
        actionTimer = 0f;
        AddLog("Pierwsza licytacja.");
    }

    private void BeginAnimatedDraw(PokerPlayer p, List<int> indices)
    {
        if (indices.Count > 4) indices = indices.GetRange(0, 4);

        animating = true;
        animatingPlayer = p;
        indicesToRemove = new List<int>(indices);
        indicesToRemove.Sort((a, b) => b.CompareTo(a)); // Sortujemy od końca żeby indeksy się nie przesuwały przy usuwaniu
        p.cardsToDiscard.Clear();
        p.cardsToDiscard.AddRange(indicesToRemove);

        cardsToAdd.Clear();
        foreach (int idx in indicesToRemove)
            cardsToAdd.Add(DrawForPlayer(p, c => IsFavorableReplacement(p.hand, idx, c)));

        p.hasDiscarded = true;
        p.lastAction = PokerActionKind.Draw;
        p.lastActionAmount = indicesToRemove.Count;
        drawTimer = actionTimer = 0f; // muck rośnie przy faktycznym odrzuceniu kart w AnimateDrawStep
        AddLog($"{p.name} wymienia {indices.Count} kart.");
    }

    private Card DrawForPlayer(PokerPlayer player, Func<Card, bool> isFavorable) =>
        player is HumanPokerPlayer ? CasinoLuckBoost.Draw(deck, isFavorable) : CasinoLuckBoost.DrawUnfavorable(deck, isFavorable);

    private bool IsFavorableReplacement(List<Card> hand, int discardIndex, Card candidate)
    {
        if (discardIndex < 0 || discardIndex >= hand.Count) return false;
        var candidateHand = new List<Card>(hand) { [discardIndex] = candidate };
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
            {
                Card mucked = animatingPlayer.hand[idx];
                animatingPlayer.hand.RemoveAt(idx);
                muckCards.Add(mucked); // karta odlatuje na kupkę muck - animację rysuje Tester
                MuckCount++;
            }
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
        actionTimer = 0f;
        NextPlayerInDraw();
    }

    private int NextFundedPlayerIndex(int from)
    {
        for (int step = 1; step <= players.Count; step++)
        {
            int idx = (from + step) % players.Count;
            if (players[idx].chips > 0) return idx;
        }
        return -1;
    }

    private void NextPlayerInDraw()
    {
        if (players.Count == 0) return;
        currentPlayerIndex = (currentPlayerIndex + 1) % players.Count;
        SkipNonDrawingPlayers();
    }

    private void SkipNonDrawingPlayers()
    {
        for (int g = 0; g < players.Count * 2 && (ActivePlayer.folded || ActivePlayer.allIn || ActivePlayer.hasDiscarded); g++)
            currentPlayerIndex = (currentPlayerIndex + 1) % players.Count;
    }

    private void StartDrawPhase()
    {
        phase = PokerPhase.Draw;
        raisesThisStreet = currentBet = 0;
        actionTimer = 0f;
        foreach (var p in players) { p.hasDiscarded = false; p.cardsToDiscard.Clear(); p.ResetForStreet(); }
        currentPlayerIndex = (dealerIndex + 1) % players.Count;
        SkipNonDrawingPlayers();
    }

    private void StartSecondBetting()
    {
        phase = PokerPhase.SecondBetting;
        foreach (var p in players) p.ResetForStreet();
        actedThisStreet.Clear();
        currentBet = raisesThisStreet = 0;
        lastFullRaiseSize = bigBlind;
        actionTimer = 0f;
        currentPlayerIndex = (dealerIndex + 1) % players.Count;
        SkipFoldedAndAllIn();
    }

    private void NextPlayer()
    {
        if (players.Count == 0) return;
        currentPlayerIndex = (currentPlayerIndex + 1) % players.Count;
        SkipFoldedAndAllIn();
    }

    private void SkipFoldedAndAllIn()
    {
        for (int g = 0; g < players.Count * 2 && (ActivePlayer.folded || ActivePlayer.allIn); g++)
            currentPlayerIndex = (currentPlayerIndex + 1) % players.Count;
    }

    private bool AllBetsEqual()
    {
        var active = players.Where(p => !p.folded && !p.allIn).ToList();
        return active.Count == 0 || active.All(p => p.currentBet == currentBet);
    }

    private bool EveryoneActed() => players.All(p => p.folded || p.allIn || actedThisStreet.Contains(p));
    private bool IsBettingRoundComplete() => AllBetsEqual() && (EveryoneActed() || CountBettablePlayers() <= 1);
    private bool IsDrawRoundComplete() => players.All(p => p.folded || p.allIn || p.hasDiscarded);

    private void BeginShowdown()
    {
        phase = PokerPhase.Showdown;
        actionTimer = 0f;
        lastPayouts.Clear();
        foreach (var p in players.Where(p => !p.folded))
            AddLog($"{p.name}: {string.Join(" ", p.hand)} -> {PokerHand.Evaluate(p.hand).Name()}");
    }

    // Rozlicza główną pulę oraz pule boczne (side poty przy All-In) i pobiera 5% prowizji kasyna
    private void SettleShowdown()
    {
        var evaluated = players.Where(p => !p.folded).ToDictionary(p => p, p => PokerHand.Evaluate(p.hand));
        var sidePots = new List<SidePot>();
        lastPayouts.Clear();

        int previousLevel = 0;
        foreach (int level in players.Select(p => p.totalBetThisHand).Where(a => a > 0).Distinct().OrderBy(a => a))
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
                continue;
            }
            if (eligible.Count == 0) { if (sidePots.Count > 0) sidePots[^1].amount += sidePot; continue; }
            sidePots.Add(new SidePot { amount = sidePot, eligible = eligible });
        }

        lastRake = (int)(pot * Math.Clamp(rakePercent, 0f, 1f));
        int rakeRemaining = lastRake;
        foreach (var sp in sidePots)
        {
            int spRake = Math.Min(rakeRemaining, sp.amount);
            rakeRemaining -= spRake;
            int payout = sp.amount - spRake;

            PokerHand best = sp.eligible.Select(p => evaluated[p]).Aggregate((a, b) => PokerHand.Compare(b, a) > 0 ? b : a);
            var winners = sp.eligible
                .Where(p => PokerHand.Compare(evaluated[p], best) == 0)
                .OrderBy(p => (players.IndexOf(p) - dealerIndex + players.Count - 1) % players.Count)
                .ToList();

            int share = payout / winners.Count, rem = payout % winners.Count;
            for (int i = 0; i < winners.Count; i++)
            {
                int win = share + (i < rem ? 1 : 0);
                winners[i].chips += win;
                lastPayouts[winners[i]] = (lastPayouts.TryGetValue(winners[i], out int cur) ? cur : 0) + win;
            }
            AddLog($"{string.Join(", ", winners.Select(p => p.name))} wygrywa {payout}$ z ukladem {best.Name()}.");
        }

        pot = 0;
        phase = PokerPhase.Finished;
    }

    private void AwardPot(PokerPlayer winner)
    {
        int maxOpp = players.Where(p => p != winner).Select(p => p.totalBetThisHand).DefaultIfEmpty(0).Max();
        int uncalled = Math.Max(0, winner.totalBetThisHand - maxOpp);
        if (uncalled > 0) { winner.chips += uncalled; winner.totalBetThisHand -= uncalled; pot -= uncalled; }

        lastRake = (int)(pot * Math.Clamp(rakePercent, 0f, 1f));
        int payout = pot - lastRake;
        winner.chips += payout;
        lastPayouts.Clear();
        lastPayouts[winner] = payout;
        AddLog($"Wszyscy spasowali. {winner.name} wygrywa {payout}$.");
        pot = 0;
        phase = PokerPhase.Finished;
    }

    private void AddLog(string s) { log.Add(s); if (log.Count > 30) log.RemoveAt(0); }
}
