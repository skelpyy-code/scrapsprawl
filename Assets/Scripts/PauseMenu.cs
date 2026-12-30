using UnityEngine;

public class PauseMenu : MonoBehaviour
{
    public void ResumeGame()
    {
        PauseMenuManager.Instance.ResumeGame();
    }

    public void LeaveLobby()
    {
        PauseMenuManager.Instance.LeaveLobby();
    }
}
