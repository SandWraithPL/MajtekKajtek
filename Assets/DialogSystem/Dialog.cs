using Assets.Quest_System;
using System.Collections.Generic;
using UnityEngine;

public class Dialog
{
    public NPCName mainNPC;
    public QuestID questID;
    public int stepID;
    public int miniID;
    [TextArea(3, 10)]
    public List<Sentence> sentences;

    public Dialog() { }
    public Dialog(NPCName mainNPC) // do pustych
    {
        this.mainNPC = mainNPC;
    }

    public Dialog(NPCName mainNPC, QuestID questID, int stepID, List<Sentence> sentences)
    {
        this.mainNPC = mainNPC;
        this.questID = questID;
        this.stepID = stepID;
        this.sentences = sentences;
    }

    public Dialog(NPCName mainNPC, QuestID questID, int stepID, int miniID, List<Sentence> sentences)
    {
        this.mainNPC = mainNPC;
        this.questID = questID;
        this.stepID = stepID;
        this.miniID = miniID;
        this.sentences = sentences;
    }

    public string ShowQuestName()
    {
        return questID + "." + stepID;
    }
}

public class Sentence
{
    public string text;
    public NPCName characterName;

    public Sentence(NPCName characterName, string text)
    {
        this.characterName = characterName;
        this.text = text;
    }
}