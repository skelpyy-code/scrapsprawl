using UnityEngine;
using UnityEngine.UI;
using Steamworks;
using TMPro;
using Mirror;

public class PlayerListItem : MonoBehaviour
{
    public string PlayerName;
    public int ConnectionId;
    public ulong PlayerSteamID;

    private bool AvatarReceived;

    public TextMeshProUGUI PlayerNameText;
    public RawImage PlayerIcon;
    public GameObject kickButton;

    protected Callback<AvatarImageLoaded_t> ImageLoaded;



    private void Start()
    {
        ImageLoaded = Callback<AvatarImageLoaded_t>.Create(OnImageLoaded);
        if (!AvatarReceived)
        {
            GetPlayerIcon();
        }
    }

    public void TryKickThisPlayer()
    {
        LobbyController.Instance.KickPlayer(PlayerSteamID);
    }

    void GetPlayerIcon()
    {
        int ImageID = SteamFriends.GetLargeFriendAvatar((CSteamID)PlayerSteamID);
        if (ImageID == -1)
            return;
        PlayerIcon.texture = GetSteamImageAsTexture(ImageID);
    }

    public void SetPlayerValues()
    {
        if (PlayerName != null)
            PlayerNameText.text = PlayerName.Length > 16 ? PlayerName.Substring(0, 16) + "..." : PlayerName;
        else
        {
            PlayerNameText.color = Color.red;
            PlayerNameText.text = "Uh oh...";
        }

        bool isHost = NetworkServer.activeHost;
        bool isLocalPlayer = PlayerSteamID == SteamUser.GetSteamID().m_SteamID;

        kickButton.SetActive(isHost && !isLocalPlayer);
    }

    private void OnImageLoaded(AvatarImageLoaded_t callback)
    {
        if (callback.m_steamID.m_SteamID == PlayerSteamID)
        {
            PlayerIcon.texture = GetSteamImageAsTexture(callback.m_iImage);
        }
        else return;
    }

    private Texture2D GetSteamImageAsTexture(int iImage)
    {
        Texture2D texture = null;

        bool isValid = SteamUtils.GetImageSize(iImage, out uint width, out uint height);
        if (isValid)
        {
            byte[] image = new byte[width * height * 4];

            isValid = SteamUtils.GetImageRGBA(iImage, image, (int)(width * height * 4));

            if (isValid)
            {
                texture = new Texture2D((int)width, (int)height, TextureFormat.RGBA32, false, true);
                texture.LoadRawTextureData(image);
                texture.Apply();
            }
        }
        AvatarReceived = true;
        return FlipTexture(texture);
    }

    private Texture2D FlipTexture(Texture2D original)
    {
        Color[] pixels = original.GetPixels();
        Color[] flipped = new Color[pixels.Length];

        int width = original.width;
        int height = original.height;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                flipped[y * width + x] = pixels[y * width + (width - 1 - x)];
            }
        }

        Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        result.SetPixels(flipped);
        result.Apply();

        return result;
    }
}
