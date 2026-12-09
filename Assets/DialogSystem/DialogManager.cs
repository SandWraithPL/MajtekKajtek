using Assets.Quest_System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

public class DialogManager : MonoBehaviour
{
    public QuestSystem system;
    public SceneInfo sceneInfo;

    public GameObject dialogPanel;
    public TextMeshProUGUI dialogText;

    public List<Dialog> AllDialogList;


    #region Make Quest List
    public void MakeDialogList()
    {
        Debug.Log("MAKE QUEST LIST FUNCTION");
        AllDialogList = new List<Dialog>();

        foreach (Quest quest in system.AllQuestList)
        {
            foreach (Step step in quest.steps)
            {
                if (step.typ == Typ.TALK)
                {
                    AllDialogList.Add(DialogRepository(quest.ID, step.ID));
                }
                else if (step.typ == Typ.MINI)
                {
                    MiniSteps stepWithMini = (MiniSteps)step;
                    foreach (Step mini in stepWithMini.miniSteps)
                    {
                        if (mini.typ == Typ.TALK)
                        {
                            AllDialogList.Add(DialogRepository(quest.ID, step.ID, mini.ID));
                        }
                    }
                }
            }
        }
        sceneInfo.ifListMaked = true;
        sceneInfo.DialogList = AllDialogList;
    }
    private Dialog DialogRepository(QuestID questNumber, int stepID)
    {
        // Conut: 11
        // A1.1 | A2.2 | A3.1 | A4.0 | A4.3

        List<Sentence> sentences = new List<Sentence>();
        NPCName mainNPC = NPCName.None;

        #region QUEST A
        if (questNumber == QuestID.MyciePokladu)
        {
            if (stepID == 1)
            {
                mainNPC = NPCName.Kapitan;
                sentences.Add(new Sentence(NPCName.Kapitan, "hej player!"));
                sentences.Add(new Sentence(NPCName.Player, "hejka!"));
                sentences.Add(new Sentence(NPCName.Kapitan, "idziemy dalej"));
            }
        }
        else if (questNumber == QuestID.A2)
        {
            if (stepID == 2)
            {
                // mainNPC = NPCName.None;
                // put sentences here
            }
        }
        else if (questNumber == QuestID.A3)
        {
            if (stepID == 1)
            {
                // mainNPC = NPCName.None;
                // put sentences here
            }
        }
        else if (questNumber == QuestID.A4)
        {
            if (stepID == 0)
            {
                // mainNPC = NPCName.None;
                // put sentences here
            }
            else if (stepID == 3)
            {
                // mainNPC = NPCName.None;
                // put sentences here
            }
        }
        #endregion

        return new Dialog(mainNPC, questNumber, stepID, sentences);
    }

    private Dialog DialogRepository(QuestID questNumber, int stepID, int miniID)
    {
        // Conut: 6
        // A2.0 mini: A2.0.0 | A2.0.1 | A2.0.2
        // A4.1 mini: A4.0.0 | A4.0.1 | A4.0.2

        List<Sentence> sentences = new List<Sentence>();
        NPCName mainNPC = NPCName.None;

        #region MINI QUEST
        if (questNumber == QuestID.A2 && stepID == 0)
        {
            if (miniID == 0)
            {
                // mainNPC = NPCName.None;
                // put sentences here
                mainNPC = NPCName.Marlenka;
                sentences.Add(new Sentence(NPCName.Marlenka, "hej player!"));
                sentences.Add(new Sentence(NPCName.Player, "hejka!"));
            }
            else if (miniID == 1)
            {
                // mainNPC = NPCName.None;
                // put sentences here
                mainNPC = NPCName.Kapitan;
                sentences.Add(new Sentence(NPCName.Kapitan, "hej player!"));
                sentences.Add(new Sentence(NPCName.Player, "hejka!"));
            }
        }
        else if (questNumber == QuestID.A4 && stepID == 1)
        {
            if (miniID == 0)
            {
                // mainNPC = NPCName.None;
                // put sentences here
            }
            else if (miniID == 1)
            {
                // mainNPC = NPCName.None;
                // put sentences here
            }
            else if (miniID == 2)
            {
                // mainNPC = NPCName.None;
                // put sentences here
            }
        }

        #endregion

        return new Dialog(mainNPC, questNumber, stepID, miniID, sentences);
    }
    #endregion
}