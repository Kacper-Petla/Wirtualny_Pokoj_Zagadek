using System;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class CardManager : NetworkBehaviour
{
    [Serializable]
    public struct ConditionalRiddleData
    {
        [TextArea(2, 4)]
        public string riddleDescription;
        public int expectedDenominator;
    }

    [SerializeField] private TMP_Text riddleDisplayText;
    [SerializeField] private TMP_Text statusFeedbackText;

    [SerializeField] private CardContainer cardDropZone;

    [SerializeField] private GameObject keyItem;

    [Header("R_Audio")]
    [SerializeField] private AudioSource r_audioSource;
    [SerializeField] private AudioClip[] sounds = new AudioClip[1];

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip successSound;
    [SerializeField] private AudioClip errorSound;

    private readonly ConditionalRiddleData[] prebakedRiddles = new ConditionalRiddleData[]
    {
        new ConditionalRiddleData
        {
            riddleDescription = "Wylosowa³em jedn¹ z 52 klasycznych kart. Zdradzê Ci sekret... to na pewno jest <b>figura</b> (Walet, Dama, Król).\n" +
                                "Jakie jest prawdopodobieñstwo, ¿e karta le¿¹ca przed Tob¹ to <b>Dama Kier</b>?\n\n" +
                                "U³ó¿ na stole karty pomocnicze sumuj¹ce siê do <b>mianownika</b> u³amka.",
            expectedDenominator = 12
        },
        new ConditionalRiddleData
        {
            riddleDescription = "Wylosowa³em jedn¹ z 52 klasycznych kart. Zdradzê Ci sekret... to na pewno jest <b>figura lub As</b> (Walet, Dama, Król, As).\n" +
                                "Jakie jest prawdopodobieñstwo, ¿e karta le¿¹ca przed Tob¹ to <b>As Pik</b>?\n\n" +
                                "U³ó¿ na stole karty pomocnicze sumuj¹ce siê do <b>mianownika</b> u³amka.",
            expectedDenominator = 16
        },
        new ConditionalRiddleData
        {
            riddleDescription = "Wylosowa³em jedn¹ z 52 klasycznych kart. Zdradzê Ci sekret... to na pewno karta <b>czerwona</b> (Kier lub Karo).\n" +
                                "Jakie jest prawdopodobieñstwo, ¿e karta le¿¹ca przed Tob¹ to <b>Król Karo</b>?\n\n" +
                                "U³ó¿ na stole karty pomocnicze sumuj¹ce siê do <b>mianownika</b> u³amka.",
            expectedDenominator = 26
        },
        new ConditionalRiddleData
        {
            riddleDescription = "Wylosowa³em jedn¹ z 52 klasycznych kart. Zdradzê Ci sekret... to na pewno <b>czerwona figura</b> (Walet, Dama lub Król w kolorze Kier/Karo).\n" +
                                "Jakie jest prawdopodobieñstwo, ¿e karta le¿¹ca przed Tob¹ to <b>Walet Kier</b>?\n\n" +
                                "U³ó¿ na stole karty pomocnicze sumuj¹ce siê do <b>mianownika</b> u³amka.",
            expectedDenominator = 6
        },
        new ConditionalRiddleData
        {
            riddleDescription = "Wylosowa³em jedn¹ z 52 klasycznych kart. Zdradzê Ci sekret... to na pewno <b>jeden z Króli</b>.\n" +
                                "Jakie jest prawdopodobieñstwo, ¿e karta le¿¹ca przed Tob¹ to <b>Król Trefl</b>?\n\n" +
                                "U³ó¿ na stole karty pomocnicze sumuj¹ce siê do <b>mianownika</b> u³amka.",
            expectedDenominator = 4
        }
    };

    public readonly NetworkVariable<bool> IsPuzzleCompleted = new(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> selectedRiddleIndex = new(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedRiddleText = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedFeedbackText = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    public override void OnNetworkSpawn()
    {
        syncedRiddleText.OnValueChanged += (o, n) => { if (riddleDisplayText != null) riddleDisplayText.text = n.ToString(); };
        syncedFeedbackText.OnValueChanged += (o, n) => { if (statusFeedbackText != null) statusFeedbackText.text = n.ToString(); };
        IsPuzzleCompleted.OnValueChanged += HandleCompletedChanged;

        ApplyRewardState(IsPuzzleCompleted.Value);

        if (riddleDisplayText != null && !syncedRiddleText.Value.IsEmpty)
            riddleDisplayText.text = syncedRiddleText.Value.ToString();

        if (statusFeedbackText != null && !syncedFeedbackText.Value.IsEmpty)
            statusFeedbackText.text = syncedFeedbackText.Value.ToString();

        if (IsServer)
        {
            InitPuzzle();
        }
    }

    private void InitPuzzle()
    {
        int chosen = UnityEngine.Random.Range(0, prebakedRiddles.Length);
        selectedRiddleIndex.Value = chosen;

        syncedRiddleText.Value = prebakedRiddles[chosen].riddleDescription;
        syncedFeedbackText.Value = "<color=yellow>U³ó¿ odpowiedni¹ sumê kart i naciœnij przycisk.</color>";

        Debug.Log($"[Cards] Cel: {prebakedRiddles[chosen].expectedDenominator}");
    }

    public void DisplayRiddle()
    {
        if (IsServer && !IsPuzzleCompleted.Value)
        {
            syncedFeedbackText.Value = "<color=yellow>U³ó¿ odpowiedni¹ sumê kart i naciœnij przycisk.</color>";
            syncedRiddleText.Value = prebakedRiddles[selectedRiddleIndex.Value].riddleDescription;

            PlaySound(0);
        }
    }


    public void OnSubmitButtonPressed()
    {
        if (IsPuzzleCompleted.Value || cardDropZone == null) return;

        int currentSum = cardDropZone.CurrentTotalSum.Value;
        int expected = prebakedRiddles[selectedRiddleIndex.Value].expectedDenominator;

        if (currentSum == expected)
        {
            IsPuzzleCompleted.Value = true;
            syncedFeedbackText.Value = $"<color=green>POPRAWNY MIANOWNIK (1/{expected})! PRZEDMIOT ODBLOKOWANY.</color>";
            PlayAudio(1);
        }
        else
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterWrongAnswer();
            }

            syncedFeedbackText.Value = $"<color=red>B£¥D: Suma to {currentSum}, a nie poprawny mianownik.</color>";
            PlayAudio(2);
        }
    }

    private void HandleCompletedChanged(bool oldVal, bool newVal)
    {
        ApplyRewardState(newVal);
    }

    private void ApplyRewardState(bool revealed)
    {
        if (keyItem == null) return;

        var renderers = keyItem.GetComponentsInChildren<Renderer>(true);
        foreach (var r in renderers) r.enabled = revealed;

        var colliders = keyItem.GetComponentsInChildren<Collider>(true);
        foreach (var c in colliders) c.enabled = revealed;

        if (keyItem.TryGetComponent<GrabbableObject>(out var grabbable))
        {
            grabbable.enabled = revealed;
        }

        if (IsServer && keyItem.TryGetComponent<Rigidbody>(out var rb))
        {
            rb.isKinematic = !revealed;
            rb.useGravity = revealed;
        }
    }

    private void PlayAudio(int soundId)
    {
        if (audioSource == null) return;
        if (soundId == 1 && successSound != null) audioSource.PlayOneShot(successSound);
        else if (soundId == 2 && errorSound != null) audioSource.PlayOneShot(errorSound);
    }

    private void PlaySound(int number)
    {
        if (GameManager.Instance == null || GameManager.Instance.AudioMode.Value != AudioMuteMode.MuteVoices)
        {
            if (r_audioSource == null) return;

            if (sounds[number] != null)
            {
                r_audioSource.clip = sounds[number];
                r_audioSource.Play();
            }
        }
    }
}