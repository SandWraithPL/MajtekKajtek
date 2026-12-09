using Assets.Quest_System;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class QuestSystem : MonoBehaviour
{
    public SceneInfo sceneInfo;

    [Header("Current Quest Info")]
    public int CountQuest = 0; // chyba do usuni�cia ALE idk
    public int CurrentQuestID;
    public string CurrentQuestName;
    public Quest CurrentQuest;
    public int CurrentStepID;
    public int StepsInTheQuest;
    public int CurrentMiniID;
    public int CurrentHowMini = 0;
    public int HowMiniToComplete = 0;

    [Header("Other")]
    public Quest[] AllQuestList;
    public DialogManager dialogManager;

    [Header("Quest UI")]
    public GameObject stagePopUp;
    public TextMeshProUGUI questMain_TMP;
    public GameObject questMainStep_GO;

    public GameObject miniStep0_GO, miniStep1_GO, miniStep2_GO;

    [Space]
    public Texture2D checkIMG;
    public Texture2D uncheckIMG;

    private float currentTime = 0.0f, executedTime = 0.0f, timeToWait = 1.0f, timeToWaitPOP = 1.0f;
    private bool isNextStep = false, isPopShown = false;

    public int countQ = 0;
    private int QuestCount;

    public enum questState
    {
        NOT_STARTED,
        STARTED,
        IN_PROGRESS,
        FINISHED
    }

    public void Start()
    {
        Debug.Log("start Quest System");

        // MAKE LIST
        QuestCount = Enum.GetNames(typeof(QuestID)).Length;
        AllQuestList = new Quest[QuestCount];
        MakeQuestsList();
        dialogManager.MakeDialogList();

        // START QUEST
        CurrentQuestID = 0;
        SetQuest();
        Debug.Log("NAZWA: " + CurrentQuest.name);
        sceneInfo.CurrentQuestID = CurrentQuest.ID;
        sceneInfo.CurrentStepID = CurrentStepID;
    }

    private void Update()
    {
        currentTime = Time.time;

        // time code here
        if (isNextStep)//executedTime != 0.0f && )
        {
            if (currentTime - executedTime > timeToWait)
            {
                isNextStep = false; // cu� setactive nie dzia�a z czasem :/
                executedTime = 0.0f;

                if (CurrentQuest.steps[CurrentStepID].typ != Typ.MINI || CurrentHowMini == HowMiniToComplete) // sprawd� czemu currhowmini i how to mini to complete nie jest r�wne
                {// bo ogl po 3 rozmowach nie idzie dalej, sprawd� czemu
                    if (CurrentStepID < StepsInTheQuest - 1)
                        CurrentStepID++;
                    else
                    {
                        CurrentQuestID++;
                        CurrentStepID = 0;
                        isPopShown = true;
                        stagePopUp.SetActive(true); // popraw tu cos z popupem
                        executedTime = Time.time;
                        Debug.Log("ending bo tak");
                    }

                    CurrentQuest = AllQuestList[CurrentQuestID];

                    countQ++;
                    sceneInfo.CurrentQuestID = CurrentQuest.ID;
                    sceneInfo.CurrentStepID = CurrentStepID;
                    SetQuest();
                }
            }
        }

        // time code here
        if (isPopShown)
        {
            if (currentTime - executedTime > timeToWaitPOP)
            {
                isPopShown = false;
                Debug.Log("endd");
                executedTime = 0.0f;
                stagePopUp.SetActive(false);
            }
        }
    }

    public void NextStep()
    {
        isNextStep = true;
        executedTime = Time.time;

        bool isAllMiniCompleted = true;

        if (CurrentQuest.steps[CurrentStepID].typ == Typ.MINI)
        {
            CurrentHowMini++;
            MiniSteps mini = (MiniSteps)CurrentQuest.steps[CurrentStepID];

            if (mini.miniSteps[0].Completed)
                miniStep0_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
            else
            {
                miniStep0_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;
                isAllMiniCompleted = false;
            }
            if (mini.miniSteps[1].Completed)
                miniStep1_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
            else
            {
                miniStep1_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;
                isAllMiniCompleted = false;
            }
            if (mini.miniSteps[2].Completed)
                miniStep2_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
            else
            {
                miniStep2_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;
                isAllMiniCompleted = false;
            }
        }
        if (isAllMiniCompleted || CurrentQuest.steps[CurrentStepID].typ != Typ.MINI || CurrentHowMini == HowMiniToComplete)
            questMainStep_GO.GetComponentInChildren<RawImage>().texture = checkIMG;

        CountQuest++;
    }

    public void NextStep(int miniID)
    {
        CurrentHowMini++;
        MiniSteps mini = (MiniSteps)CurrentQuest.steps[CurrentStepID];

        if (mini.miniSteps[0].Completed)
            miniStep0_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
        else
            miniStep0_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;

        if (mini.miniSteps[1].Completed)
            miniStep1_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
        else
            miniStep1_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;

        if (mini.miniSteps[2].Completed)
            miniStep2_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
        else
            miniStep2_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;

        isNextStep = true;
        executedTime = Time.time;
        CountQuest++;
    }


    #region Setup
    private void SetQuest()
    {
        CurrentQuest = AllQuestList[CurrentQuestID];
        CurrentQuestName = CurrentQuest.name;
        StepsInTheQuest = CurrentQuest.steps.Length;
        setCurrentQuestion();
    }
    private void setCheckState()
    {
        if (CurrentQuest.steps[CurrentStepID].Completed == true)
            questMainStep_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;
        else if (CurrentQuest.steps[CurrentStepID].Completed == false)
            questMainStep_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;

        if (CurrentQuest.steps[CurrentStepID].typ == Typ.MINI)
        {
            MiniSteps mini = (MiniSteps)CurrentQuest.steps[CurrentStepID];

            if (mini.miniSteps[0].Completed == true)
                miniStep0_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
            else if (mini.miniSteps[0].Completed == false)
                miniStep0_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;

            if (mini.miniSteps.Length >= 2 && mini.miniSteps[1].Completed == true)
                miniStep0_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
            else if (mini.miniSteps.Length >= 2 && mini.miniSteps[1].Completed == false)
                miniStep0_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;

            if (mini.miniSteps.Length >= 3 && mini.miniSteps[2].Completed == true)
                miniStep0_GO.GetComponentInChildren<RawImage>().texture = checkIMG;
            else if (mini.miniSteps.Length >= 3 && mini.miniSteps[2].Completed == false)
                miniStep0_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;
        }
    }

    public void setCurrentQuestion()
    {
        Debug.Log("SET CURRENT QUESTION");

        questMain_TMP.text = AllQuestList[CurrentQuestID].name + ": " + CurrentQuest.title;
        questMainStep_GO.GetComponentInChildren<RawImage>().texture = uncheckIMG;
        RawImage[] powerNodes = miniStep0_GO.GetComponentsInChildren<RawImage>();

        foreach (RawImage powerNode in powerNodes)
        {
            if (powerNode.transform.parent != this.transform) continue; // Skip this object, we only want the immediate children
            powerNode.texture = uncheckIMG;
            // Do something here
        }

        int stepID = CurrentStepID;
        Debug.Log("------INFO-----");
        Debug.Log("STEP ID: " + CurrentStepID);
        Debug.Log("CQUEST NAME: " + CurrentQuest.name);
        Debug.Log("title: " + CurrentQuest.steps[CurrentStepID].Title);
        questMainStep_GO.GetComponentInChildren<TextMeshProUGUI>().text = CurrentQuest.steps[CurrentStepID].Title;

        if (CurrentQuest.steps[CurrentStepID].typ == Typ.MINI)
        {
            CurrentHowMini = 0;

            MiniSteps mini = (MiniSteps)CurrentQuest.steps[stepID];
            HowMiniToComplete = mini.miniSteps.Length;
        }

        for (int i = 0; i < StepsInTheQuest - 1; i++)
        {
            if (CurrentQuest.steps[stepID].typ == Typ.MINI)
            {
                MiniSteps mini = (MiniSteps)CurrentQuest.steps[stepID];
                miniStep0_GO.SetActive(true);
                miniStep0_GO.GetComponentInChildren<TextMeshProUGUI>().text = mini.miniSteps[0].Title;
                if (mini.miniSteps.Length >= 2)
                {
                    miniStep1_GO.SetActive(true);
                    miniStep1_GO.GetComponentInChildren<TextMeshProUGUI>().text = mini.miniSteps[1].Title;

                    if (mini.miniSteps.Length == 3)
                    {
                        miniStep2_GO.SetActive(true);
                        miniStep2_GO.GetComponentInChildren<TextMeshProUGUI>().text = mini.miniSteps[2].Title;
                    }
                }
            }
            else
            {
                miniStep0_GO.SetActive(false);
                miniStep1_GO.SetActive(false);
                miniStep2_GO.SetActive(false);
            }
        }
    }
    #endregion
    #region Make Quest List
    private void MakeQuestsList()
    {
        foreach (var value in Enum.GetValues(typeof(QuestID)))
        {
            AllQuestList[(int)value] = QuestRepository((QuestID)value);
        }
    }

    private Step[] steps;

    private Quest QuestRepository(QuestID questNumber)
    {
        // Quest(string name, string title, Step[] steps)
        string name = questNumber.ToString();
        string title = "";

        switch (questNumber)
        {
            // QUESTS  A
            case QuestID.A0:
                title = "Witaj na statku!";

                steps = new Step[2];
                steps[0] = new GoThereStep(0, "Rozejrzyj się po statku");
                steps[1] = new TalkStep(1, "Porozmawiaj z Kapitanem");
                break;

            // QUESTS WITH SPECIFIC TOPIC
            case QuestID.MyciePokladu:
                title = "Mycie pokładu";

                steps = new Step[3];
                steps[0] = new TalkStep(0, "Porozmawiaj z Kapitanem.");
                steps[1] = new GoThereStep(1, "Umyj pokład.");
                steps[2] = new TalkStep(2, "Porozmawiaj z Kapitanem.");
                break;

            case QuestID.PrzyniesCosKomus:
                title = "Przynieś cos XX";

                steps[0] = new TalkStep(0, "Porozmawiaj z XX");
                steps[1] = new CollectStep(1, "Znajdź 1 xx", 1);
                steps[2] = new TalkStep(2, "Porozmawian z XX");
                break;

            default:
                title = "none";
                steps = new Step[0];
                break;
                // Quest(string name, string title, Step[] steps)
        }
        return new Quest(questNumber, name, title, steps);
    }
    #endregion
}