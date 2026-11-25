using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class SlotLever : NetworkBehaviour, IInteractable
{
    [SerializeField] private SlotManager slotManager;
    [SerializeField] private int machineIndex;
    [SerializeField] private AudioClip s_pullSound;
    [SerializeField] private AudioClip f_pullSound;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    private readonly NetworkVariable<bool> isUnlocked = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public void SetUnlocked(bool unlocked)
    {
        if (IsServer) isUnlocked.Value = unlocked;
    }

    public void Interact()
    {
        PullLever();
    }

    private void PullLever()
    {
        

        if (isUnlocked.Value && slotManager != null)
        {
            if (audioSource != null && s_pullSound != null)
            {
                audioSource.PlayOneShot(s_pullSound);
            }

            slotManager.CheckSolution(machineIndex);
        }
        else if (audioSource != null && f_pullSound != null)
        {
            audioSource.PlayOneShot(f_pullSound);
        }
    }
}