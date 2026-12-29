using UnityEngine;
using Mirror;

public class RoundManager : NetworkBehaviour
{
    [SyncVar(hook = nameof(OnRoundStateChanged))]
    public RoundState State = RoundState.Waiting;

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

    [Server]
    public void StartRound()
    {
        if (State != RoundState.Waiting)
            return;

        // Do setup and start logic here. 

        State = RoundState.InProgress;
    }

    [Server]
    public void EndRound()
    {
        if (State != RoundState.InProgress)
            return;

        // Do any cleanup here

        State = RoundState.Finished;
        Manager.ReturnToLobby();
    }

    private void OnRoundStateChanged(RoundState oldState, RoundState newState)
    {
        if (isClient)
        {
            // Update ui or something. Stuff that should happen locally for each client including the hosts client
        }
    }
}

public enum RoundState
{
    Waiting,
    InProgress,
    Finished
}