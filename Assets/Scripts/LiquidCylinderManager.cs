using System;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class LiquidCylinderManager : NetworkBehaviour
{
    [Serializable]
    public struct SectorData
    {
        public int probA, defectA;
        public int probB, defectB;
        public int probC, defectC;
        public int expectedPermille;
    }

    [Header("Displays & Note")]
    [SerializeField] private TMP_Text noteContentText;
    [SerializeField] private TMP_Text feedbackText;

    [SerializeField] private SimpleButton valveHandleInteractable;

    [SerializeField] private LiquidCylinder[] cylinders = new LiquidCylinder[2];

    [SerializeField] private DoorLocked exitDoor;

    [SerializeField] private ParticleSystem steamParticleSystem;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip successSound;
    [SerializeField] private AudioClip errorResetSound;

    private readonly SectorData[] prebakedSets = new SectorData[]
    {
        new SectorData { probA = 50, defectA = 2, probB = 30, defectB = 5, probC = 20, defectC = 10, expectedPermille = 45 },
        new SectorData { probA = 40, defectA = 5, probB = 40, defectB = 2, probC = 20, defectC = 6,  expectedPermille = 40 },
        new SectorData { probA = 60, defectA = 3, probB = 20, defectB = 4, probC = 20, defectC = 7,  expectedPermille = 40 },
        new SectorData { probA = 50, defectA = 4, probB = 30, defectB = 3, probC = 20, defectC = 8,  expectedPermille = 45 }
    };

    public readonly NetworkVariable<bool> IsSteamCutOff = new(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> IsValveInstalled = new(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> selectedIndex = new(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedNote = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedFeedback = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private void Awake()
    {
        if (steamParticleSystem != null)
        {
            steamParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            steamParticleSystem.gameObject.SetActive(false);
        }
    }

    public override void OnNetworkSpawn()
    {
        syncedNote.OnValueChanged += (o, n) => { if (noteContentText != null) noteContentText.text = n.ToString(); };
        syncedFeedback.OnValueChanged += (o, n) => { if (feedbackText != null) feedbackText.text = n.ToString(); };
        IsValveInstalled.OnValueChanged += HandleValveInstalledChanged;
        IsSteamCutOff.OnValueChanged += HandleSteamCutOffChanged;

        if (noteContentText != null && !syncedNote.Value.IsEmpty)
            noteContentText.text = syncedNote.Value.ToString();

        if (feedbackText != null && !syncedFeedback.Value.IsEmpty)
            feedbackText.text = syncedFeedback.Value.ToString();

        if (IsSteamCutOff.Value)
        {
            StopAndHideSteamParticles();
        }

        if (IsServer)
        {
            InitDataset();
        }

        UpdateValveInteractableState(IsValveInstalled.Value);
    }

    public override void OnNetworkDespawn()
    {
        IsValveInstalled.OnValueChanged -= HandleValveInstalledChanged;
        IsSteamCutOff.OnValueChanged -= HandleSteamCutOffChanged;
    }

    public void StartSteamParticles()
    {
        if (IsSteamCutOff.Value || steamParticleSystem == null) return;

        steamParticleSystem.gameObject.SetActive(true);
        steamParticleSystem.Play(true);
    }

    public void StopAndHideSteamParticles()
    {
        if (steamParticleSystem == null) return;

        steamParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        steamParticleSystem.gameObject.SetActive(false);
    }

    private void HandleSteamCutOffChanged(bool oldVal, bool newVal)
    {
        if (newVal)
        {
            StopAndHideSteamParticles();
        }
    }

    private void InitDataset()
    {
        int idx = UnityEngine.Random.Range(0, prebakedSets.Length);
        selectedIndex.Value = idx;

        var d = prebakedSets[idx];
        syncedNote.Value = $"Wys≥aliúmy zapytania do trzech sektorÛw. System losuje sektor z prawdopodobieÒstwem:\n\n" +
                           $"ï <b>Sektor A (Czerwony)</b>: {d.probA}% (wadliwe: {d.defectA}%)\n" +
                           $"ï <b>Sektor B (Niebieski)</b>: {d.probB}% (wadliwe: {d.defectB}%)\n" +
                           $"ï <b>Sektor C (Zielony)</b>: {d.probC}% (wadliwe: {d.defectC}%)\n\n" +
                           $"Oblicz ca≥kowite prawdopodobieÒstwo wylosowania wadliwego øetonu. " +
                           $"Ustaw poziom w promilach na cylindrach ciúnienia i przekrÍÊ zawÛr bezpieczeÒstwa.";

        syncedFeedback.Value = "<color=yellow>BRAK KURKA ZAWORU. ZNAJDè ELEMENT W SALI.</color>";

        Debug.Log($"[LiquidCylinder] Cel: {d.expectedPermille}");
    }

    public void InstallValveHandle()
    {
        if (!IsServer || IsValveInstalled.Value) return;

        IsValveInstalled.Value = true;
        syncedFeedback.Value = "<color=yellow>KUREK ZAMONTOWANY. USTAW WARTOåCI NA CYLINDRACH.</color>";
    }

    public void OnValveTurned()
    {
        if (IsSteamCutOff.Value) return;

        int totalEntered = 0;
        foreach (var c in cylinders)
        {
            if (c != null) totalEntered += c.Value;
        }

        int target = prebakedSets[selectedIndex.Value].expectedPermille;

        if (totalEntered == target)
        {
            IsSteamCutOff.Value = true;
            StopAndHideSteamParticles();
            syncedFeedback.Value = "<color=green>ZAW”R ODCINAJ•CY ZAMKNI TY. PARA USUNI TA.</color>";
            PlayAudio(0);

            if (exitDoor != null)
            {
                exitDoor.UnlockDoor();
            }
        }
        else
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterWrongAnswer();
            }

            foreach (var c in cylinders)
            {
                if (c != null) c.ResetValue();
            }

            syncedFeedback.Value = $"<color=red>NIEPOPRAWNE CIåNIENIE ({totalEntered}â). ZRESETOWANO POZIOMY.</color>";
            PlayAudio(1);
        }
    }

    private void HandleValveInstalledChanged(bool oldVal, bool newVal)
    {
        UpdateValveInteractableState(newVal);
    }

    private void UpdateValveInteractableState(bool isInstalled)
    {
        if (valveHandleInteractable != null)
        {
            valveHandleInteractable.enabled = isInstalled;
            if (valveHandleInteractable.TryGetComponent<Collider>(out var col))
            {
                col.enabled = isInstalled;
            }
        }
    }

    private void PlayAudio(int soundId)
    {
        if (audioSource == null) return;
        if (soundId == 0 && successSound != null) audioSource.PlayOneShot(successSound);
        else if (soundId == 1 && errorResetSound != null) audioSource.PlayOneShot(errorResetSound);
    }
}