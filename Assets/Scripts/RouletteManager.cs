using System;
using System.Text;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class RouletteManager : NetworkBehaviour
{
    private const int NumberCount = 9;

    [SerializeField] private RouletteChip targetChip;
    [SerializeField] private TMP_Text riddleDisplay;
    [SerializeField] private TMP_Text numbersDisplay;

    [SerializeField] private DoorItem keyItem;
    [SerializeField] private Transform rouletteLidTransform;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] sounds = new AudioClip[4];

    private float openHeightOffset = 0f; 
    private float openXOffset = 0f;
    private Vector3 openRotationEuler = new Vector3(90f, 0f, 0f);

    private string riddleText = $"<mark=#FFFFFF0F><color=white>Maszyna zaciê³a siê. Za ka¿dym razem wypada mediana z ostatnich {NumberCount} losowañ. Obstaw j¹ i zakrêæ by wygraæ!</color></mark>";
    private string winMessage = "<mark=#FFFFFF0F><color=green>W³aœciwe pole obstawione. Oto twoja nagroda.</color></mark>";
    private string loseMessage = "<mark=#FFFFFF0F><color=red>B³êdne pole obstawione.</color></mark>";
    private string noChipMessage = "<mark=#FFFFFF0F><color=red>¯eton nie znajduje siê na ¿adnym polu!</color></mark>";

    private readonly NetworkVariable<int> correctFieldValue = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> IsSolved = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedNumbersText = new(
        string.Empty,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedRiddleText = new(
        string.Empty,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private Vector3 initialLidPosition;
    private Quaternion initialLidRotation;
    private Vector3 targetLidPosition;
    private Quaternion targetLidRotation;

    private void Awake()
    {
        if (rouletteLidTransform != null)
        {
            initialLidPosition = rouletteLidTransform.localPosition;
            initialLidRotation = rouletteLidTransform.localRotation;

            targetLidPosition = initialLidPosition + Vector3.forward * openXOffset + Vector3.up * openHeightOffset;
            targetLidRotation = initialLidRotation * Quaternion.Euler(openRotationEuler);
        }
    }

    public override void OnNetworkSpawn()
    {
        syncedNumbersText.OnValueChanged += OnNumbersChanged;
        syncedRiddleText.OnValueChanged += OnRiddleTextChanged;
        IsSolved.OnValueChanged += OnSolvedChanged;

        ApplyRewardState(IsSolved.Value);

        if (!syncedNumbersText.Value.IsEmpty && numbersDisplay != null)
        {
            numbersDisplay.text = syncedNumbersText.Value.ToString();
        }

        if (!syncedRiddleText.Value.IsEmpty && riddleDisplay != null)
        {
            riddleDisplay.text = syncedRiddleText.Value.ToString();
        }

        if (IsSolved.Value && rouletteLidTransform != null)
        {
            rouletteLidTransform.localPosition = targetLidPosition;
            rouletteLidTransform.localRotation = targetLidRotation;
        }

        if (IsServer)
        {
            GeneratePuzzle();
            syncedRiddleText.Value = riddleText;
        }
    }

    public override void OnNetworkDespawn()
    {
        syncedNumbersText.OnValueChanged -= OnNumbersChanged;
        syncedRiddleText.OnValueChanged -= OnRiddleTextChanged;
        IsSolved.OnValueChanged -= OnSolvedChanged;
    }

    public void DisplayRiddle()
    {
        if (IsServer)
        {
            syncedRiddleText.Value = riddleText;

            PlaySound(0);
        }
    }

    private void OnNumbersChanged(FixedString512Bytes oldVal, FixedString512Bytes newVal)
    {
        if (numbersDisplay != null && !newVal.IsEmpty)
        {
            numbersDisplay.text = newVal.ToString();
        }
    }

    private void OnRiddleTextChanged(FixedString512Bytes oldVal, FixedString512Bytes newVal)
    {
        if (riddleDisplay != null && !newVal.IsEmpty)
        {
            riddleDisplay.text = newVal.ToString();
        }
    }

    private void OnSolvedChanged(bool oldVal, bool newVal)
    {
        if (newVal && rouletteLidTransform != null)
        {
            rouletteLidTransform.localPosition = targetLidPosition;
            rouletteLidTransform.localRotation = targetLidRotation;
        }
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

        if (keyItem.TryGetComponent<Rigidbody>(out var rb))
        {
            rb.isKinematic = !revealed;
        }
    }

    private void GeneratePuzzle()
    {
        if (!IsServer) return;

        int[] generatedNumbers = new int[NumberCount];
        int[] sortedCopy = new int[NumberCount];

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("<b>Ostatnio wylosowane:</b>");

        for (int i = 0; i < NumberCount; i++)
        {
            int val = UnityEngine.Random.Range(0, 37);
            generatedNumbers[i] = val;
            sortedCopy[i] = val;

            if(val <= 9)
            {
                sb.AppendLine($"{i + 1}.\t  {val}");
            }
            else
            {
                sb.AppendLine($"{i + 1}.\t{val}");
            }
        }

        syncedNumbersText.Value = sb.ToString();

        int med = NumberCount / 2;
        Array.Sort(sortedCopy);
        correctFieldValue.Value = sortedCopy[med];

        Debug.Log($"[Ruletka] Mediana: {correctFieldValue.Value}");
    }

    public void Verify()
    {
        if (IsSolved.Value)
        {
            return;
        }

        if (targetChip == null || targetChip.CurrentField == null)
        {
            syncedRiddleText.Value = noChipMessage;
            PlaySound(3);
            return;
        }

        int placedValue = targetChip.CurrentField.FieldValue;

        if (placedValue == correctFieldValue.Value)
        {
            IsSolved.Value = true;
            syncedRiddleText.Value = winMessage;
            PlaySound(1);
        }
        else
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterWrongAnswer();
            }

            syncedRiddleText.Value = loseMessage;
            PlaySound(2);
        }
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