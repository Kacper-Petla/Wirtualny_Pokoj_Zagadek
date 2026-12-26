using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class SlotLever : NetworkBehaviour, IInteractable
{
    [SerializeField] private SlotManager slotManager;
    [SerializeField] private int machineIndex;
    [SerializeField] private AudioClip s_pullSound;
    [SerializeField] private AudioClip f_pullSound;

    [Header("Animation")]
    [SerializeField] private Transform leverPivot;
    [SerializeField] private Vector3 pullRotationOffset = new Vector3(45f, 0f, 0f);
    [SerializeField] private float animSpeed = 8f;
    [SerializeField] private float resetDelay = 0.6f;

    private AudioSource audioSource;
    private Quaternion defaultLocalRotation;
    private Quaternion pulledLocalRotation;
    private Coroutine pullRoutine;

    private readonly NetworkVariable<bool> isUnlocked = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<bool> pull_animation = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (leverPivot == null) leverPivot = transform;

        defaultLocalRotation = leverPivot.localRotation;
        pulledLocalRotation = defaultLocalRotation * Quaternion.Euler(pullRotationOffset);
    }

    private void Update()
    {
        Quaternion targetRot = pull_animation.Value ? pulledLocalRotation : defaultLocalRotation;
        leverPivot.localRotation = Quaternion.Slerp(leverPivot.localRotation, targetRot, Time.deltaTime * animSpeed);
    }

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
        if (pull_animation.Value) return;

        if (isUnlocked.Value && slotManager != null)
        {
            if (audioSource != null && s_pullSound != null)
            {
                audioSource.PlayOneShot(s_pullSound);
            }

            slotManager.CheckSolution(machineIndex);

            if (IsServer)
            {
                if (pullRoutine != null) StopCoroutine(pullRoutine);
                pullRoutine = StartCoroutine(PullRoutine());
            }
        }
        else if (audioSource != null && f_pullSound != null)
        {
            audioSource.PlayOneShot(f_pullSound);
        }
    }

    private IEnumerator PullRoutine()
    {
        pull_animation.Value = true;
        isUnlocked.Value = false;

        yield return new WaitForSeconds(resetDelay);

        pull_animation.Value = false;
        isUnlocked.Value = true;
        pullRoutine = null;
    }
}