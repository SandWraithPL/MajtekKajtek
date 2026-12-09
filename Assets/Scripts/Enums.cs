using System.Collections;
using UnityEngine;

namespace Assets.Quest_System
{
    public enum QuestID // 11
    {
        MyciePokladu,
        WiazanieLin,
        RegulacjaZagli,
        PrzyniesCosKomus,
        A0, A1, A2, A3, A4, // 5
    };

    public enum NPCName
    {
        [InspectorName("NPC/Player")] Player,
        [InspectorName("NPC/Kapitan")] Kapitan,
        [InspectorName("NPC/Marlenka")] Marlenka,
        None
    }
}