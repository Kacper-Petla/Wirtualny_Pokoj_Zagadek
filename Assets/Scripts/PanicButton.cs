using Unity.Netcode;
using UnityEngine;

public class PanicButton : NetworkBehaviour, IInteractable
{
    [SerializeField] private GrabbableObject[] targetObjects;
    [SerializeField] private AudioClip clickSound;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    public void Interact()
    {
        if (audioSource != null && clickSound != null)
        {
            audioSource.PlayOneShot(clickSound);
        }

        if (targetObjects == null || targetObjects.Length == 0) return;

        foreach (var obj in targetObjects)
        {
            if (obj != null)
            {
                obj.ResetToOrigin();
            }
        }
    }
}