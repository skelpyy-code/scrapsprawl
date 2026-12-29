using Mirror;
using Steamworks;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CustomNetworkManager : NetworkManager
{
    [SerializeField] private PlayerObjectController GamePlayerPrefab;
    public List<PlayerObjectController> GamePlayers { get; } = new List<PlayerObjectController>();

    // Callbacks
    protected Callback<LobbyCreated_t> LobbyCreated;
    protected Callback<GameLobbyJoinRequested_t> JoinRequested;
    protected Callback<LobbyEnter_t> LobbyEnetered;

    public ulong CurrentLobbyID;
    private const string HostAddressKey = "HostAddress";

    public static CustomNetworkManager Instance { get; private set; }

    public override void Awake()
    {
        base.Awake(); // handles the singleton, duplicates and DontDestroyOnLoad

        if (singleton == this)
            Instance = this;
    }

    public override void OnDestroy()
    {
        LobbyCreated?.Dispose();
        JoinRequested?.Dispose();
        LobbyEnetered?.Dispose();
        base.OnDestroy();
    }

    public override void OnStopClient()
    {
        if (CurrentLobbyID != 0)
        {
            SteamMatchmaking.LeaveLobby(new CSteamID(CurrentLobbyID));
            CurrentLobbyID = 0;
        }
    }

    public override void Start()
    {
        base.Start();

        if (!SteamManager.Initialized)
        {
            Debug.LogError("SteamManager not Initialized");
            return;
        }

        LobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
        JoinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
        LobbyEnetered = Callback<LobbyEnter_t>.Create(OnLobbyEnetered);
    }

    public void HostLobby()
    {
        if (NetworkServer.active || NetworkClient.active || CurrentLobbyID != 0)
            return;

        SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, maxConnections);
    }


    private void OnLobbyCreated(LobbyCreated_t callback)
    {
        if (callback.m_eResult != EResult.k_EResultOK)
            return;

        Debug.Log("Lobby created successfuly.");

        StartHost();

        SteamMatchmaking.SetLobbyData(new CSteamID(callback.m_ulSteamIDLobby), HostAddressKey, SteamUser.GetSteamID().ToString());
        SteamMatchmaking.SetLobbyData(new CSteamID(callback.m_ulSteamIDLobby), "name", SteamFriends.GetPersonaName().ToString() + "'s LOBBY");
    }

    private void OnJoinRequested(GameLobbyJoinRequested_t callback)
    {
        Debug.Log("Request to join lobby.");
        SteamMatchmaking.JoinLobby(callback.m_steamIDLobby);
    }

    private void OnLobbyEnetered(LobbyEnter_t callback)
    {
        // Everyone
        CurrentLobbyID = callback.m_ulSteamIDLobby; ;

        // Clients
        if (NetworkServer.active)
            return;

        networkAddress = SteamMatchmaking.GetLobbyData(new CSteamID(callback.m_ulSteamIDLobby), HostAddressKey);

        StartClient();
    }



    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        if (SceneManager.GetActiveScene().name == "Lobby")
        {
            PlayerObjectController GamePlayerInstance = Instantiate(GamePlayerPrefab);

            GamePlayerInstance.ConnectionID = conn.connectionId;
            GamePlayerInstance.PlayerIdNumber = GamePlayers.Count + 1;
            GamePlayerInstance.PlayerSteamID = (ulong)SteamMatchmaking.GetLobbyMemberByIndex((CSteamID)CurrentLobbyID, GamePlayers.Count);

            NetworkServer.AddPlayerForConnection(conn, GamePlayerInstance.gameObject);
        }
    }

    public void StartGame(string SceneName)
    {
        if (!NetworkServer.activeHost)
            return;

        SteamMatchmaking.SetLobbyJoinable((CSteamID)CurrentLobbyID, false);

        Debug.Log("Server Changing Scene");
        ServerChangeScene(SceneName);
    }

    public void ReturnToLobby()
    {
        if (!NetworkServer.active)
            return;

        SteamMatchmaking.SetLobbyJoinable((CSteamID)CurrentLobbyID, true);
        ServerChangeScene("Lobby"); 
    }

    public void LeaveLobby()
    {
        if (CurrentLobbyID != 0)
        {
            SteamMatchmaking.LeaveLobby(new CSteamID(CurrentLobbyID));
            CurrentLobbyID = 0;
        }

        if (NetworkServer.activeHost)
        {
            StopHost();
        }
        else if (NetworkClient.active)
        {
            StopClient();
        }
    }

    public void KickPlayer(ulong steamId)
    {
        if (!NetworkServer.active)
            return;

        foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
        {
            if (conn.identity == null)
                continue;

            PlayerObjectController player = conn.identity.GetComponent<PlayerObjectController>();

            if (player == null || player.PlayerSteamID != steamId)
                continue;

            if (conn == NetworkServer.localConnection)
                return;

            conn.Disconnect();
            return;
        }
    }
}
