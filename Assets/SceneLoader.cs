using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    [Header("目标场景索引")]
    [Tooltip("输入要加载的场景在Build Settings中的索引号")]
    public int sceneIndex = 1;

    public void LoadSceneByIndex()
    {
        SceneManager.LoadScene(sceneIndex);
    }
}