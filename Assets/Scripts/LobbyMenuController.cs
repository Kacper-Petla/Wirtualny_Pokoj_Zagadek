using TMPro;
using Unity.Netcode;
using UnityEngine;

public class LobbyMenuController : NetworkBehaviour
{
    [Header("Displays")]
    [SerializeField] private TMP_Text skipTutorialStatusText;
    [SerializeField] private TMP_Text muteAudioStatusText;

    public override void OnNetworkSpawn()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SkipTutorial.OnValueChanged += OnSkipOptionChanged;
            UpdateSkipDisplay(GameManager.Instance.SkipTutorial.Value);

            GameManager.Instance.AudioMode.OnValueChanged += OnAudioModeChanged;
            UpdateAudioDisplay(GameManager.Instance.AudioMode.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SkipTutorial.OnValueChanged -= OnSkipOptionChanged;
            GameManager.Instance.AudioMode.OnValueChanged -= OnAudioModeChanged;
        }
    }

    public void OnToggleAudioModePressed()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.CycleAudioMode();
        }
    }

    private void OnAudioModeChanged(AudioMuteMode oldMode, AudioMuteMode newMode)
    {
        UpdateAudioDisplay(newMode);
    }

    private void UpdateAudioDisplay(AudioMuteMode mode)
    {
        if (muteAudioStatusText == null) return;

        switch (mode)
        {
            case AudioMuteMode.AllEnabled:
                muteAudioStatusText.text = "DèWI K:\n<color=green>W£•CZONY</color>";
                break;
            case AudioMuteMode.MuteVoices:
                muteAudioStatusText.text = "DèWI K:\n<color=yellow>WYCISZONE G£OSY</color>";
                break;
            case AudioMuteMode.MuteAll:
                muteAudioStatusText.text = "DèWI K:\n<color=red>WYCISZONE WSZYSTKO</color>";
                break;
        }
    }

    private void OnSkipOptionChanged(bool oldVal, bool newVal)
    {
        UpdateSkipDisplay(newVal);
    }

    private void UpdateSkipDisplay(bool isSkipped)
    {
        if (skipTutorialStatusText != null)
        {
            skipTutorialStatusText.text = isSkipped
                ? "POMI— TUTORIAL?:\n<color=red>TAK</color>"
                : "POMI— TUTORIAL?:\n<color=green>NIE</color>";
        }
    }

    public void OnToggleSkipPressed()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ToggleSkipTutorial();
        }
    }

    public void OnStartButtonPressed()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartGame();
        }
    }
}