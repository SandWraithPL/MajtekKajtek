using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuScript : MonoBehaviour
{
    public static void StartGame()
    {
        Debug.Log("Start");
        GameManager.StartGame();
    }
    public static void QuitGame()
    {
        Debug.Log("oki");
        Application.Quit();
    }
}
