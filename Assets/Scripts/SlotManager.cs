using System;
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class SlotManager : NetworkBehaviour
{
    public enum PuzzleStage
    {
        WaitingForGhost,
        Machine1_Active,
        Machine2_Active,
        Completed
    }

    [Header("Displays")]
    [SerializeField] private TMP_Text ghostDialogueDisplay;
    [SerializeField] private TMP_Text board1Display;
    [SerializeField] private TMP_Text board2Display;

    [SerializeField] private GameObject wallNoteRoot;
    [SerializeField] private TMP_Text noteTextDisplay;


    [Header("Machines & Levers")]
    [SerializeField] private SlotMachine machine1;
    [SerializeField] private SlotLever lever1;
    [SerializeField] private SlotMachine machine2;
    [SerializeField] private SlotLever lever2;

    [Header("Rewards")]
    [SerializeField] private GameObject rewardNote;
    [SerializeField] private GameObject rewardKey;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] sounds = new AudioClip[8];

    public readonly NetworkVariable<PuzzleStage> CurrentStage = new(
        PuzzleStage.WaitingForGhost,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedGhostText = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );
    private readonly NetworkVariable<FixedString512Bytes> syncedBoard1Text = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );
    private readonly NetworkVariable<FixedString512Bytes> syncedBoard2Text = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );
    private readonly NetworkVariable<FixedString512Bytes> syncedNoteText = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<bool> isNotePinnedToWall = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private int[] targetCode1 = new int[3];
    private int[] targetCode2 = new int[3];

    private string introDialogue1 = "<mark=#FFFFFF0F><color=white>Odkryłem, że ten automat ma ciekawą zasadę - jackpot można zdobyć, trafiając średnią arytmetyczną z 5 ostatnich wygranych!</color></mark>";
    private string riddleDialogue1 = "<mark=#FFFFFF0F><color=white>Odkryłem, że ten automat ma ciekawą zasadę - jackpot można zdobyć, trafiając średnią arytmetyczną z 5 ostatnich wygranych!</color></mark>";
    private string introDialogue2 = "<mark=#FFFFFF0F><color=green>Wszędzie szukałem tej kartki, spisałem na niej, ile razy wypadła dana kombinacja na automacie po drugiej stronie, gdyż posiada podobną wadę, że jackpot to średnia wygranych, ale z całego dnia.</color></mark>";
    private string riddleDialogue2 = "<mark=#FFFFFF0F><color=white>Użyj mnożników z kartki i wygranych z tabliczki, by obliczyć średnią ważoną na drugim automacie.</color></mark>";
    private string successDialogue = "<mark=#FFFFFF0F><color=green>Niewiarygodne! To klucz do drzwi wyjściowych.</color></mark>";
    private string failDialogue = "<mark=#FFFFFF0F><color=red>To chyba nie jest poprawna liczba.</color></mark>";
    private string alreadySolvedDialogue = "<mark=#FFFFFF0F><color=white>Dziękuję za pomoc, zagadka została już rozwiązana.</color></mark>";
    private string pickupDialogue = "<mark=#FFFFFF0F><color=white>Zapiski z automatu trafiły na ścianę! Teraz oblicz średnią ważoną.</color></mark>";

    public override void OnNetworkSpawn()
    {
        syncedGhostText.OnValueChanged += OnGhostTextChanged;
        syncedBoard1Text.OnValueChanged += OnBoard1TextChanged;
        syncedBoard2Text.OnValueChanged += OnBoard2TextChanged;
        syncedNoteText.OnValueChanged += OnNoteTextChanged;
        CurrentStage.OnValueChanged += OnStageChanged;
        isNotePinnedToWall.OnValueChanged += OnNotePinnedChanged;

        if (ghostDialogueDisplay != null && !syncedGhostText.Value.IsEmpty) ghostDialogueDisplay.text = syncedGhostText.Value.ToString();
        if (board1Display != null && !syncedBoard1Text.Value.IsEmpty) board1Display.text = syncedBoard1Text.Value.ToString();
        if (board2Display != null && !syncedBoard2Text.Value.IsEmpty) board2Display.text = syncedBoard2Text.Value.ToString();
        if (noteTextDisplay != null && !syncedNoteText.Value.IsEmpty) noteTextDisplay.text = syncedNoteText.Value.ToString();

        ApplyStageVisuals(CurrentStage.Value);
        ApplyNoteWallState(isNotePinnedToWall.Value);

        if (IsServer && CurrentStage.Value == PuzzleStage.WaitingForGhost)
        {
            GeneratePuzzlesData();
        }
    }

    public override void OnNetworkDespawn()
    {
        syncedGhostText.OnValueChanged -= OnGhostTextChanged;
        syncedBoard1Text.OnValueChanged -= OnBoard1TextChanged;
        syncedBoard2Text.OnValueChanged -= OnBoard2TextChanged;
        syncedNoteText.OnValueChanged -= OnNoteTextChanged;
        CurrentStage.OnValueChanged -= OnStageChanged;
        isNotePinnedToWall.OnValueChanged -= OnNotePinnedChanged;
    }

    private void OnGhostTextChanged(FixedString512Bytes oldVal, FixedString512Bytes newVal)
    {
        if (ghostDialogueDisplay != null) ghostDialogueDisplay.text = newVal.ToString();
    }

    private void OnBoard1TextChanged(FixedString512Bytes oldVal, FixedString512Bytes newVal)
    {
        if (board1Display != null) board1Display.text = newVal.ToString();
    }

    private void OnBoard2TextChanged(FixedString512Bytes oldVal, FixedString512Bytes newVal)
    {
        if (board2Display != null) board2Display.text = newVal.ToString();
    }

    private void OnNoteTextChanged(FixedString512Bytes oldVal, FixedString512Bytes newVal)
    {
        if (noteTextDisplay != null) noteTextDisplay.text = newVal.ToString();
    }

    private void OnStageChanged(PuzzleStage oldStage, PuzzleStage newStage)
    {
        ApplyStageVisuals(newStage);
    }

    private void OnNotePinnedChanged(bool oldVal, bool newVal)
    {
        ApplyNoteWallState(newVal);
    }

    private void ApplyStageVisuals(PuzzleStage stage)
    {
        bool showPhysicalNote = (stage == PuzzleStage.Machine2_Active) && !isNotePinnedToWall.Value;
        SetItemActive(rewardNote, showPhysicalNote);

        SetItemActive(rewardKey, stage == PuzzleStage.Completed);
    }

    public void PinNoteToWall()
    {
        if (!IsServer || isNotePinnedToWall.Value) return;

        isNotePinnedToWall.Value = true;
        syncedGhostText.Value = pickupDialogue;

        PlaySound(7);
    }

    private void ApplyNoteWallState(bool pinned)
    {
        if (wallNoteRoot != null)
        {
            wallNoteRoot.SetActive(pinned);
        }

        if (noteTextDisplay != null)
        {
            noteTextDisplay.gameObject.SetActive(pinned);
        }

        if (pinned)
        {
            SetItemActive(rewardNote, false);
        }
    }

    private void SetItemActive(GameObject item, bool active)
    {
        if (item == null) return;
        var renderers = item.GetComponentsInChildren<Renderer>(true);
        foreach (var r in renderers) r.enabled = active;

        var colliders = item.GetComponentsInChildren<Collider>(true);
        foreach (var c in colliders) c.enabled = active;

        if (item.TryGetComponent<GrabbableObject>(out var grabbable))
        {
            grabbable.enabled = active;
        }

        if (IsServer && item.TryGetComponent<Rigidbody>(out var rb))
        {
            rb.isKinematic = !active;
            rb.useGravity = active;
        }
    }
   

    public void InteractGhost()
    {
        if (CurrentStage.Value == PuzzleStage.WaitingForGhost)
        {
            CurrentStage.Value = PuzzleStage.Machine1_Active;
            lever1.SetUnlocked(true);
            syncedGhostText.Value = introDialogue1;

            PlaySound(0);
        }
        else if (CurrentStage.Value == PuzzleStage.Machine1_Active)
        {
            syncedGhostText.Value = riddleDialogue1;

            PlaySound(1);
        }
        else if (CurrentStage.Value == PuzzleStage.Machine2_Active)
        {
            syncedGhostText.Value = riddleDialogue2;

            PlaySound(3);
        }
        else
        {
            syncedGhostText.Value = alreadySolvedDialogue;

            PlaySound(6);
        }
    }

    public void CheckSolution(int machineIndex)
    {
        if (!IsServer) return;

        if (machineIndex == 0 && CurrentStage.Value == PuzzleStage.Machine1_Active)
        {
            if (machine1 == null) return;
            int[] vals = machine1.GetCurrentValues();
            bool isCorrect = (vals[0] == targetCode1[0] && vals[1] == targetCode1[1] && vals[2] == targetCode1[2]);

            if (isCorrect)
            {
                CurrentStage.Value = PuzzleStage.Machine2_Active;
                lever1.SetUnlocked(false);
                lever2.SetUnlocked(true);
                syncedGhostText.Value = introDialogue2;

                PlaySound(2);
            }
            else
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.RegisterWrongAnswer();
                }

                syncedGhostText.Value = failDialogue;

                PlaySound(5);
            }
        }
        else if (machineIndex == 1 && CurrentStage.Value == PuzzleStage.Machine2_Active)
        {
            if (machine2 == null) return;
            int[] vals = machine2.GetCurrentValues();
            bool isCorrect = (vals[0] == targetCode2[0] && vals[1] == targetCode2[1] && vals[2] == targetCode2[2]);

            if (isCorrect)
            {
                CurrentStage.Value = PuzzleStage.Completed;
                lever2.SetUnlocked(false);
                syncedGhostText.Value = successDialogue;

                PlaySound(4);
            }
            else
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.RegisterWrongAnswer();
                }

                syncedGhostText.Value = failDialogue;

                PlaySound(5);
            }
        }
    }

    private void GeneratePuzzlesData()
    {
        // 1. ZAGADKA 1: Średnia arytmetyczna 5 losowych okrągłych liczb 3-cyfrowych
        // Losujemy docelową średnią od 180 do 420 (zawsze kończy się na 0)
        int mean1 = UnityEngine.Random.Range(18, 43) * 10;
        int targetSum = mean1 * 5;

        int[] vals = new int[5];
        int safetyCounter = 0;

        while (safetyCounter < 100)
        {
            safetyCounter++;
            int currentSum = 0;

            // Losujemy 4 pierwsze liczby (wielokrotności 10) w zakresie [mean1 - 80, mean1 + 80]
            int minVal = Mathf.Max(100, mean1 - 80);
            int maxVal = Mathf.Min(650, mean1 + 80);

            for (int i = 0; i < 4; i++)
            {
                vals[i] = UnityEngine.Random.Range(minVal / 10, (maxVal / 10) + 1) * 10;
                currentSum += vals[i];
            }

            // Wyliczamy 5. liczbę tak, aby suma zgadzała się co do dziesiątki
            int fifthVal = targetSum - currentSum;

            // Sprawdzamy, czy 5. liczba jest 3-cyfrowa (100 - 700) i nie jest równa samej średniej
            if (fifthVal >= 100 && fifthVal <= 700 && fifthVal != mean1)
            {
                vals[4] = fifthVal;

                // Sprawdzamy, czy mediana nie jest przypadkiem równa średniej
                int[] sorted = (int[])vals.Clone();
                System.Array.Sort(sorted);
                if (sorted[2] != mean1)
                {
                    break; // Mamy idealny, w pełni losowy zestaw!
                }
            }
        }

        // Przetasowanie (Fisher-Yates), aby wyliczona 5. liczba nie była zawsze na końcu
        for (int i = vals.Length - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (vals[i], vals[j]) = (vals[j], vals[i]);
        }

        syncedBoard1Text.Value = $"Ostatnie wygrane:\n {vals[0]}\n {vals[1]}\n {vals[2]}\n {vals[3]}\n {vals[4]}";

        targetCode1 = ExtractDigits(mean1);
        machine1.SetupReelOptions(targetCode1);

        // 2. ZAGADKA 2: Średnia ważona (Wartość oczekiwana)
        // Wagi sumują się do 10: w1 + w2 + w3 = 10
        int w1 = 5;
        int w2 = 3;
        int w3 = 2;

        // Wartości wygranych pomnożone 10x (np. 100, 150, 200...)
        int val1 = UnityEngine.Random.Range(2, 6) * 50;  // 100 - 250
        int val2 = UnityEngine.Random.Range(4, 9) * 50;  // 200 - 400
        int val3 = UnityEngine.Random.Range(8, 15) * 50; // 400 - 700

        // Wynik całkowity bez przecinka (np. (5*100 + 3*200 + 2*400) / 10 = 190)
        int mean2 = (w1 * val1 + w2 * val2 + w3 * val3) / 10;

        syncedBoard2Text.Value = $"Nagrody:\n3x🍒 - {val1}\n3x🔔 - {val2}\n3x💎 - {val3}";
        syncedNoteText.Value = $"Zapiski częstości losowania:\n3x🍒 Wypadły {w1} razy\n3x🔔 Wypadły {w2} razy\n3x💎 Wypadły {w3} razy";

        targetCode2 = ExtractDigits(mean2);
        machine2.SetupReelOptions(targetCode2);

        Debug.Log($"[DualSlot] Maszyna 1 cel: {mean1} (Kod: {targetCode1[0]}{targetCode1[1]}{targetCode1[2]})");
        Debug.Log($"[DualSlot] Maszyna 2 cel: {mean2} (Kod: {targetCode2[0]}{targetCode2[1]}{targetCode2[2]})");
    }

    private int[] ExtractDigits(int value)
    {
        int d1 = (value / 100) % 10; // Setki
        int d2 = (value / 10) % 10;  // Dziesiątki
        int d3 = value % 10;         // Jedności
        return new int[] { d1, d2, d3 };
    }

    private void PlaySound(int number)
    {
        if (GameManager.Instance == null || GameManager.Instance.AudioMode.Value != AudioMuteMode.MuteVoices)
        {
            if (audioSource == null) return;

            if (sounds[number] != null)
            {
                audioSource.clip = sounds[number];
                audioSource.Play();
            }
        }
    }
}