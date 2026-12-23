using UnityEngine;

public class RouletteCheck : MonoBehaviour, IInteractable
{
    [SerializeField] private RouletteManager rouletteManager;
    [SerializeField] private AudioClip clickSound;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    public void Interact()
    {
        if (rouletteManager == null || rouletteManager.IsSolved.Value) return;

        if (audioSource != null && clickSound != null)
        {
            audioSource.PlayOneShot(clickSound);
        }

        rouletteManager.Verify();
    }
}