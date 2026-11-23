using UnityEngine;
using UnityEngine.SceneManagement;

public class LoadMainGame : MonoBehaviour
{
    void OnEnable()
    {
        SceneManager.LoadScene("AurickAssets", LoadSceneMode.Single);
    }
}
