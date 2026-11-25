using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

public class DoorWithSlots : NetworkBehaviour, IInteractable
{
    [SerializeField] private Transform[] snapSockets;
    [SerializeField] private GrabbableObject[] expectedItems;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] sounds = new AudioClip[2];

    public readonly NetworkVariable<bool> IsUnlocked = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    [SerializeField] private UnityEvent onInteracted;

    private bool[] placedSlots;

    private int TotalSlots => snapSockets != null ? snapSockets.Length : 0;

    private void Awake()
    {
        placedSlots = new bool[TotalSlots];
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer || IsUnlocked.Value) return;

        if (other.TryGetComponent<DoorItem>(out var snappable))
        {
            int slotIndex = snappable.SlotId;

            if (slotIndex >= 0 && slotIndex < TotalSlots && !placedSlots[slotIndex])
            {
                placedSlots[slotIndex] = true;
                snappable.SnapToSlot(snapSockets[slotIndex]);
            }
        }
    }

    public void Interact()
    {
        if (!IsServer || IsUnlocked.Value) return;

        onInteracted?.Invoke();

        if (CountPlaced() == TotalSlots)
        {
            IsUnlocked.Value = true;
            PlaySound(0);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToNextRoom();
            }
        }
        else
        {
            PlaySound(1);
            ResetMissingItems();
        }
    }

    private void ResetMissingItems()
    {
        if (expectedItems == null) return;

        for (int i = 0; i < expectedItems.Length; i++)
        {
            if (expectedItems[i] != null && expectedItems[i].gameObject.activeInHierarchy)
            {
                if (expectedItems[i].NetworkObject == null || expectedItems[i].NetworkObject.IsSpawned)
                {
                    expectedItems[i].ResetToOrigin();
                }
            }
        }
    }

    private int CountPlaced()
    {
        int count = 0;
        for (int i = 0; i < placedSlots.Length; i++)
        {
            if (placedSlots[i]) count++;
        }
        return count;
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