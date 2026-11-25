using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

public class DoorLocked : NetworkBehaviour, IInteractable
{
    public readonly NetworkVariable<bool> IsUnlocked = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] sounds = new AudioClip[2];

    public void UnlockDoor()
    {
        if (!IsServer || IsUnlocked.Value) return;

        IsUnlocked.Value = true;
    }

    public void Interact()
    {
        if (IsUnlocked.Value)
        {
            PlaySound(0);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToNextRoom();
            }
        }
        else
        {
            PlaySound(1);
        }
    }

    private void PlaySound(int number)
    {
        if (audioSource == null) return;

        if (sounds[number] != null)
        {
            audioSource.PlayOneShot(sounds[number]);
        }
    }
}