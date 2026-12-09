using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneTransition : MonoBehaviour
{
    public SceneAsset sceneToLoad;

    [SerializeField]
    public SceneInfo sceneInfo;


    public void OnTriggerEnter(Collider other)
    {
        if (other.name == "Player")//other.CompareTag("Player"))// && !other.isTrigger)
        {
            Debug.LogWarning("trigger z transition");

            sceneInfo.sceneName = sceneToLoad.name;
            //sceneInfo.setPlayerStartPosition();
            SceneManager.LoadScene(sceneToLoad.name);
        }
    }
}