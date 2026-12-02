using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SceneInfo", menuName = "Scriptable Objects/SceneInfo")]
public class SceneInfo : ScriptableObject
{
    public string currentSceneName = "";

    [Header("Don't destroy objects")]
    public GameObject player;

    public void StartSetup()
    {
        //DialogList = new List<Dialog>();
        GameObject.DontDestroyOnLoad(GameObject.Find("EventSystem"));
        GameObject.DontDestroyOnLoad(GameObject.Find("Canvas"));
    }
}
