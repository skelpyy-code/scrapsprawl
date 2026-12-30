using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PauseMenuManager : MonoBehaviour
{
    public static PauseMenuManager Instance;

    public string PauseMenuSceneName = "PauseMenu";
    private bool pauseMenuOpen;

    private CustomNetworkManager manager;

    private CustomNetworkManager Manager
    {
        get
        {
            if (manager != null)
                return manager;
            return manager = CustomNetworkManager.singleton as CustomNetworkManager;
        }
    }

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    private void Update()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame && !pauseMenuOpen)
        {
            ResumeGame();
        }
    }

    public void OpenPauseMenu()
    {
        if (pauseMenuOpen)
            return;

        SceneManager.LoadSceneAsync(SceneManager.GetSceneByName(PauseMenuSceneName).buildIndex, LoadSceneMode.Additive);
        PlayerMovement.LocalInstance.SetCursorLocked(false);

        pauseMenuOpen = true;
    }

    public void LeaveLobby()
    {
        Manager.LeaveLobby();
    }

    public void ResumeGame()
    {
        if (!pauseMenuOpen)
            return;

        PlayerMovement.LocalInstance.SetCursorLocked(true);
        SceneManager.UnloadSceneAsync(SceneManager.GetSceneByName(PauseMenuSceneName));

        pauseMenuOpen = false;
    }
}
