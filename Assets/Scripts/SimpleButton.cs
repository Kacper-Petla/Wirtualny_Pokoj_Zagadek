using UnityEngine;
using UnityEngine.Events;

public class SimpleButton : MonoBehaviour, IInteractable
{
    [SerializeField] private UnityEvent onClick;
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

        onClick?.Invoke();
    }
}