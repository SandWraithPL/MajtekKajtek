using System.Linq;
using UnityEngine.Rendering;

namespace Assets.Quest_System
{
    public class Quest
    {
        public QuestID ID { get; set; }
        public string name;
        public string title;

        public Step[] steps;
        int currentStep;

        public bool completed { get; set; }
        public int currentAmount { get; set; }
        public int requrieredAmount { get; set; }

        public Quest(QuestID ID, string name, string title, Step[] steps)
        {
            this.ID = ID;
            this.name = name;
            this.title = title;
            this.steps = steps;
            this.currentStep = -1;
        }

        public override string ToString()
        {
            return "Quest { ID: " + this.ID +
                ", name: " + this.name +
                ", steps: " + this.steps +
                ", completed: " + this.completed +
                ", title: " + this.title + " }";
        }

        public void CheckSteps()
        {
            completed = steps.All(s => s.Completed); // if all steps completed
            if (completed) EndQuest();
        }

        void EndQuest()
        {
            // or give some rewards
        }
    }
}