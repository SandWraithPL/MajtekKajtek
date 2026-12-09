using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Assets.Quest_System;

[CreateAssetMenu(fileName = "SceneInfo", menuName = "ScriptableObjects/SceneInfo")]
public class SceneInfo : ScriptableObject
{
    public string sceneName = "";
    public bool charactersInScene; // NIE USUWAJ!!

    [Header("Story Info")]
    [SerializeField] private string mission;

    [Header("Dialog & Quest Info")]
    public bool ifListMaked = false;
    public List<Dialog> DialogList;
    public bool isPlayerCanMove;
    [Space]
    public QuestID CurrentQuestID;
    public int CurrentStepID;

    [Header("Character & Items")]
    public Vector3 characterStartPosition;
    public Vector3 characterScale;
    public enum MPS { Empty, IsMaking, Ready }
    [Space]
    public List<Sprite> NPCSprites;

    [Header("Don't Destroy Objects")]
    public GameObject player;

    [Header("Scenes")]
    public SceneAsset shipScene;
    public SceneAsset casinoScene;

    public void StartSetup()
    {
        Debug.Log("start sceneInfo");
        isPlayerCanMove = true;
        //DialogList = new List<Dialog>();

        GameObject.DontDestroyOnLoad(GameObject.Find("EventSystem"));
        GameObject.DontDestroyOnLoad(GameObject.Find("Canvas"));
    }

    public void setPlayerStartPosition()
    {
        // Ship map
        if (sceneName == shipScene.name)
        {
            //characterStartPosition = new Vector3(-8, -14, (float)-0.10);
            //characterScale = new Vector3(1, 1, 1);
        }

        // Casino map
        if (sceneName == casinoScene.name)
        {
            //characterStartPosition = new Vector3(-6, (float)-0.9, (float)-0.10);
            //characterScale = new Vector3(4, 4, 1);
        }
    }
}