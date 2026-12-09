namespace Assets.Quest_System
{
    public enum Typ
    {
        COLLECT,
        MINI,
        INTERACT_WITH,
        WAIT_FOR,
        TALK,
        GO_THERE,
    }

    public abstract class Step
    {
        public Typ typ { get; set; }
        public int ID { get; set; }
        public string Title { get; set; }
        public bool Completed { get; set; }
        public int CurrentAmount { get; set; }
        public int RequrieredAmount { get; set; }

        protected Step(int ID, string title)
        {
            this.ID = ID;
            this.Title = title;
        }

        public virtual void Init()
        {
            // default init stuff
        }

        public void Evaluate()
        {
            if (CurrentAmount >= RequrieredAmount)
            {
                Complete();
            }
        }

        public void Complete()
        {
            Completed = true;
        }
    }

    #region
    public class CollectStep : Step
    {
        public int collectedItems;
        public int itemsToCollect;

        public CollectStep(int ID, string Title, int itemsToCollect) : base(ID, Title)
        {
            this.ID = ID;
            this.Title = Title;
            this.collectedItems = 0;
            this.itemsToCollect = itemsToCollect;
            this.typ = Typ.COLLECT;
        }

        private void SetTyp()
        {
            this.typ = Typ.COLLECT;
        }

        public Typ GetTyp() // to chyba możesz dać do Step
        {
            return this.typ;
        }
    }

    public class MiniSteps : Step
    {
        public int miniStepsDone;
        public int miniStepsToComplete;
        public Step[] miniSteps { get; set; }

        public MiniSteps(int ID, string Title, int miniStepsToComplete, Step[] miniSteps) : base(ID, Title)
        {
            this.ID = ID;
            this.Title = Title;
            this.miniStepsDone = 0;
            this.miniStepsToComplete = miniStepsToComplete;
            this.miniSteps = miniSteps;
            this.typ = Typ.MINI;
        }

        private void SetTyp()
        {
            this.typ = Typ.MINI;
        }

        public Typ GetTyp()
        {
            return this.typ;
        }
    }

    public class InteractWithStep : Step
    {
        public bool interacted;

        public InteractWithStep(int ID, string Title) : base(ID, Title)
        {
            this.ID = ID;
            this.Title = Title;
            this.interacted = false;
            this.typ = Typ.INTERACT_WITH;
        }

        private void SetTyp()
        {
            this.typ = Typ.INTERACT_WITH;
        }

        public Typ GetTyp()
        {
            return this.typ;
        }
    }

    public class WaitForStep : Step // *
    {
        public bool interacted;

        public WaitForStep(int ID, string Title) : base(ID, Title)
        {
            this.ID = ID;
            this.Title = Title;
            this.interacted = false;
            this.typ = Typ.WAIT_FOR;
        }
        private void SetTyp()
        {
            this.typ = Typ.WAIT_FOR;
        }

        public Typ GetTyp()
        {
            return this.typ;
        }
    }

    public class TalkStep : Step
    {
        public bool talking;
        public int tallkedTo;
        public int talkToComplete;

        public TalkStep(int ID, string Title) : base(ID, Title)
        {
            this.ID = ID;
            this.Title = Title;
            this.talking = false;
            this.typ = Typ.TALK;
        }

        public TalkStep(int ID, string Title, int talkToComplete) : base(ID, Title)
        {
            this.ID = ID;
            this.Title = Title;
            this.talking = false;
            this.tallkedTo = 0;
            this.talkToComplete = talkToComplete;
            this.typ = Typ.TALK;
        }

        private void SetTyp()
        {
            this.typ = Typ.TALK;
        }

        public Typ GetTyp()
        {
            return this.typ;
        }
    }

    public class GoThereStep : Step
    {
        public bool isInPlace;
        public int beenInLocation;
        public int locationToComplete;

        public GoThereStep(int ID, string Title) : base(ID, Title)
        {
            this.ID = ID;
            this.Title = Title;
            this.isInPlace = false;
            this.typ = Typ.GO_THERE;
        }
        public GoThereStep(int ID, string Title, int locationToComplete) : base(ID, Title) // chyba do usunięcia?
        {
            this.ID = ID;
            this.Title = Title;
            this.isInPlace = false;
            this.beenInLocation = 0;
            this.locationToComplete = locationToComplete;
            this.typ = Typ.GO_THERE;
        }

        private void SetTyp()
        {
            this.typ = Typ.GO_THERE;
        }

        public Typ GetTyp()
        {
            return this.typ;
        }
    }

    #endregion
}

