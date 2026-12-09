using System;
using System.Collections.Generic;
using System.Linq;

public enum GamePhase { Idle, Dealing, Insurance, PlayerTurns, DealerTurn, Finished }

// Cała logika Blackjacka na 6 talii (rozdanie, ubezpieczenie przy asie, tury graczy, krupier, wypłaty)
public class BlackjackGame
{
    public const int DeckCount = 6;

    public List<BlackjackPlayer> players = new List<BlackjackPlayer>();
    public List<Card> dealerHand = new List<Card>();
    public bool dealerBust;
    public bool dealerHasBlackjack;
    public bool roundFinished;
    public GamePhase phase = GamePhase.Idle;

    public float actionDelay = CasinoGameTiming.ActionPause;
    public float dealDelay = CasinoGameTiming.ActionPause;

    // Postęp animacji tasowania 0..1; >0 blokuje start nowej rundy i jest tykany przez BlackjackTester
    public float ShuffleProgress { get; set; }

    private Deck deck = new Deck(DeckCount);
    private readonly Queue<Action> dealQueue = new Queue<Action>();
    private float actionTimer;
    private int currentPlayerIndex;
    private bool dealerHoleRevealed;

    public bool CanStartRound => (phase == GamePhase.Idle || phase == GamePhase.Finished) && ShuffleProgress <= 0f;
    public bool IsDealerOpen => dealerHoleRevealed || phase == GamePhase.Finished;
    public int DealerTotal => CalculateHand(dealerHand);

    public BlackjackPlayer ActivePlayer =>
        phase == GamePhase.PlayerTurns && currentPlayerIndex < players.Count ? players[currentPlayerIndex] : null;

    public BlackjackHand ActiveHand => ActivePlayer == null ? null : FirstOpenHand(ActivePlayer);

    public void StartNewRound()
    {
        deck = new Deck(DeckCount);
        dealerHand.Clear();
        dealerBust = dealerHasBlackjack = dealerHoleRevealed = roundFinished = false;
        dealQueue.Clear();
        actionTimer = 0f;
        currentPlayerIndex = 0;
        phase = GamePhase.Dealing;

        foreach (var p in players)
        {
            p.Reset();
            p.hands.Add(new BlackjackHand());
        }

        // Rozdajemy po 2 karty każdemu i krupierowi w kolejce co 0.5s
        for (int round = 0; round < 2; round++)
        {
            foreach (var p in players)
            {
                var seated = p;
                dealQueue.Enqueue(() => { if (seated.hands.Count > 0) seated.hands[0].cards.Add(DrawForPlayer(seated, seated.hands[0])); });
            }
            dealQueue.Enqueue(() => dealerHand.Add(DrawForDealer()));
        }
        dealQueue.Enqueue(AfterDealing);
    }

    public void PlaceBet(BlackjackHand hand, int amount) => hand.bet = amount;

    // Pcha grę do przodu z przerwami 0.5s między akcjami
    public void Tick(float deltaTime)
    {
        actionTimer += deltaTime;
        float wait = phase == GamePhase.Dealing ? dealDelay : actionDelay;
        if (actionTimer < wait) return;

        if (phase == GamePhase.Dealing)
        {
            if (dealQueue.Count == 0) return;
            actionTimer = 0f;
            dealQueue.Dequeue().Invoke();
        }
        else if (phase == GamePhase.Insurance)
        {
            actionTimer = 0f;
            StepInsurance();
        }
        else if (phase == GamePhase.PlayerTurns)
        {
            actionTimer = 0f;
            AdvanceTurn();
        }
        else if (phase == GamePhase.DealerTurn)
        {
            actionTimer = 0f;
            DealerStep();
        }
    }

    public string PhaseText() => phase switch
    {
        GamePhase.Idle => "Wybierz zakład i rozdaj karty.",
        GamePhase.Dealing => "Rozdawanie kart",
        GamePhase.Insurance => "Ubezpieczenie",
        GamePhase.PlayerTurns => ActivePlayer == null ? "Tury graczy" : "Tura: " + ActivePlayer.name,
        GamePhase.DealerTurn => "Tura krupiera",
        GamePhase.Finished => "Koniec rundy",
        _ => ""
    };

    public bool WaitingForInsurance(BlackjackPlayer player) =>
        phase == GamePhase.Insurance && !player.insuranceDecided
        && players.FirstOrDefault(p => !p.insuranceDecided) == player;

    public bool TakeInsurance(BlackjackPlayer player, bool take)
    {
        if (!WaitingForInsurance(player)) return false;
        player.insuranceDecided = true;
        if (take && player.hands.Count > 0)
            player.insuranceBet = player.hands[0].bet / 2;
        if (player is HumanPlayer)
            actionTimer = 0f;
        return true;
    }

    public void Hit(BlackjackPlayer player, BlackjackHand hand)
    {
        if (!CanAct(player, hand)) return;
        hand.cards.Add(DrawForPlayer(player, hand));
        Resolve(hand);
        AfterPlayerAction(player);
    }

    public void Stand(BlackjackPlayer player, BlackjackHand hand)
    {
        if (!CanAct(player, hand)) return;
        hand.stand = true;
        AfterPlayerAction(player);
    }

    public bool DoubleDown(BlackjackPlayer player, BlackjackHand hand)
    {
        if (!CanAct(player, hand) || hand.cards.Count != 2 || hand.doubled) return false;
        hand.doubled = true;
        hand.bet *= 2;
        hand.cards.Add(DrawForPlayer(player, hand));
        Resolve(hand);
        hand.stand = true;
        AfterPlayerAction(player);
        return true;
    }

    public bool CanSplit(BlackjackPlayer player, BlackjackHand hand) =>
        CanAct(player, hand) && hand.cards.Count == 2
        && hand.cards[0].rank == hand.cards[1].rank && player.hands.Count < 4;

    public bool Split(BlackjackPlayer player, BlackjackHand hand)
    {
        if (!CanSplit(player, hand)) return false;
        bool aces = hand.cards[0].rank == Rank.Ace;
        var other = new BlackjackHand { bet = hand.bet, fromSplit = true, splitAces = aces };
        hand.fromSplit = true;
        hand.splitAces = aces;

        other.cards.Add(hand.cards[1]);
        hand.cards.RemoveAt(1);
        hand.cards.Add(DrawForPlayer(player, hand));
        other.cards.Add(DrawForPlayer(player, other));
        player.hands.Add(other);

        // Po rozdzieleniu asów w kasynie dostaje się tylko po 1 karcie i koniec tury
        if (aces) { hand.stand = true; other.stand = true; }
        else { Resolve(hand); Resolve(other); }

        AfterPlayerAction(player);
        return true;
    }

    public int CalculateHand(List<Card> hand) => BlackjackHand.ScoreCards(hand, out _);

    public int DealerUpcardValue() => dealerHand.Count == 0 ? 0 : BlackjackCardValue(dealerHand[0]);

    public bool IsBlackjack(List<Card> hand) => hand.Count == 2 && CalculateHand(hand) == 21;

    // Zwraca mnożnik zwrotu: 0 = przegrana, 1 = zwrot stawki (remis), 2 = wygrana, 2.5 = Blackjack 3:2
    public float GetHandPayout(BlackjackHand hand)
    {
        if (hand.bust) return 0f;
        if (hand.IsBlackjack()) return dealerHasBlackjack ? 1f : 2.5f;
        if (dealerHasBlackjack) return 0f;
        if (dealerBust) return 2f;

        int playerTotal = hand.Calculate(), dealerTotal = DealerTotal;
        return playerTotal > dealerTotal ? 2f : playerTotal < dealerTotal ? 0f : 1f;
    }

    public int GetInsurancePayout(BlackjackPlayer player) => dealerHasBlackjack ? player.insuranceBet * 3 : 0;

    public string GetHandResult(BlackjackHand hand)
    {
        float mult = GetHandPayout(hand);
        if (hand.IsBlackjack() && mult > 1f) return "Blackjack 3:2";
        return mult > 1f ? "Wygrana" : mult == 1f ? "Remis" : "Przegrana";
    }

    public string GetDealerDisplay()
    {
        if (dealerHand.Count == 0) return "-";
        if (dealerHand.Count == 1) return dealerHand[0].ToString();
        return IsDealerOpen ? $"{string.Join("  ", dealerHand)}  ({DealerTotal})" : $"{dealerHand[0]}  ??";
    }

    public bool DealerShowsAce() => dealerHand.Count > 0 && dealerHand[0].rank == Rank.Ace;

    private void StepInsurance()
    {
        foreach (var p in players)
        {
            if (p.insuranceDecided) continue;
            if (p is HumanPlayer) return;
            TakeInsurance(p, p.WantsInsurance(this));
            return; // Czekamy 0.5s przed kolejnym ruchem lub przejściem dalej
        }
        if (dealerHasBlackjack) StartDealerTurn();
        else BeginPlayerTurns();
    }

    private void AdvanceTurn()
    {
        if (roundFinished || phase != GamePhase.PlayerTurns) return;
        SkipFinishedPlayers();
        if (currentPlayerIndex >= players.Count) { StartDealerTurn(); return; }

        var player = players[currentPlayerIndex];
        var hand = FirstOpenHand(player);
        if (hand == null) { currentPlayerIndex++; return; }
        if (player is HumanPlayer) return;

        if (hand.cards.Count == 2 && CanSplit(player, hand) && player.WantsToSplit(this, hand))
            Split(player, hand);
        else if (hand.cards.Count == 2 && !hand.doubled && player.WantsToDouble(this, hand))
            DoubleDown(player, hand);
        else if (player.WantsToHit(this, hand))
            Hit(player, hand);
        else
            Stand(player, hand);
    }

    private void DealerStep()
    {
        if (roundFinished) return;

        // Najpierw odkrywamy zakrytą kartę krupiera i dajemy 0.5s zanim zacznie dobierać lub skończy
        if (!dealerHoleRevealed) { dealerHoleRevealed = true; return; }

        if (dealerBust || dealerHasBlackjack || players.All(p => p.hands.All(h => h.bust)) || DealerTotal >= 17)
        {
            FinishRound();
            return;
        }

        // Krupier dobiera aż osiągnie minimum 17
        dealerHand.Add(DrawForDealer());
        if (DealerTotal > 21) dealerBust = true;
    }

    private Card DrawForPlayer(BlackjackPlayer player, BlackjackHand hand) =>
        player is HumanPlayer
            ? CasinoLuckBoost.Draw(deck, c => IsFavorableDraw(hand, c))
            : CasinoLuckBoost.DrawUnfavorable(deck, c => IsFavorableDraw(hand, c));

    private Card DrawForDealer() =>
        CasinoLuckBoost.DrawUnfavorable(deck, c => IsFavorableDealerDraw(dealerHand, c));

    private bool IsFavorableDraw(BlackjackHand hand, Card candidate)
    {
        int val = BlackjackCardValue(candidate);
        if (hand.cards.Count == 0) return val >= 10;
        if (hand.cards.Count == 1)
        {
            int first = BlackjackCardValue(hand.cards[0]);
            if (first == 11) return val == 10;
            if (first == 10) return val == 11;
            return val >= 10;
        }
        int cur = CalculateHand(hand.cards);
        int next = CalculateHand(new List<Card>(hand.cards) { candidate });
        return next <= 21 && next > cur;
    }

    private bool IsFavorableDealerDraw(List<Card> hand, Card candidate)
    {
        int val = BlackjackCardValue(candidate);
        if (hand.Count == 0) return val >= 10;
        if (hand.Count == 1)
        {
            int first = BlackjackCardValue(hand[0]);
            if (first == 11) return val == 10;
            if (first == 10) return val == 11;
        }
        int next = CalculateHand(new List<Card>(hand) { candidate });
        return next >= 17 && next <= 21;
    }

    private int BlackjackCardValue(Card card) =>
        card.rank == Rank.Ace ? 11 : card.rank >= Rank.Jack ? 10 : (int)card.rank;

    private void AfterDealing()
    {
        dealerHasBlackjack = IsBlackjack(dealerHand);
        foreach (var p in players)
            foreach (var h in p.hands)
                if (h.IsOpen) Resolve(h);

        if (DealerShowsAce()) { phase = GamePhase.Insurance; actionTimer = 0f; return; }
        if (dealerHasBlackjack) StartDealerTurn();
        else BeginPlayerTurns();
    }

    private void BeginPlayerTurns()
    {
        phase = GamePhase.PlayerTurns;
        currentPlayerIndex = 0;
        actionTimer = 0f;
        SkipFinishedPlayers();
        if (currentPlayerIndex >= players.Count) StartDealerTurn();
    }

    private void StartDealerTurn()
    {
        if (phase == GamePhase.DealerTurn || phase == GamePhase.Finished) return;
        phase = GamePhase.DealerTurn;
        dealerHoleRevealed = false;
        actionTimer = 0f;
    }

    private void FinishRound()
    {
        if (roundFinished) return;
        dealerHoleRevealed = true;
        roundFinished = true;
        phase = GamePhase.Finished;
    }

    private void AfterPlayerAction(BlackjackPlayer player)
    {
        if (player is HumanPlayer) actionTimer = 0f;
        if (phase != GamePhase.PlayerTurns) return;
        SkipFinishedPlayers();
        if (currentPlayerIndex >= players.Count) StartDealerTurn();
    }

    private void SkipFinishedPlayers()
    {
        while (currentPlayerIndex < players.Count && players[currentPlayerIndex].AllHandsDone())
            currentPlayerIndex++;
    }

    private void Resolve(BlackjackHand hand)
    {
        int total = hand.Calculate();
        if (total > 21) hand.bust = true;
        else if (total == 21) hand.stand = true;
    }

    private bool CanAct(BlackjackPlayer player, BlackjackHand hand) =>
        !roundFinished && phase == GamePhase.PlayerTurns && hand != null && hand.IsOpen
        && currentPlayerIndex < players.Count && players[currentPlayerIndex] == player
        && FirstOpenHand(player) == hand;

    private BlackjackHand FirstOpenHand(BlackjackPlayer player) => player.hands.FirstOrDefault(h => h.IsOpen);
}
