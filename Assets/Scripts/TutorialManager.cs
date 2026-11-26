using System.Collections;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class TutorialManager : NetworkBehaviour
{
    public static TutorialManager Instance { get; private set; }

    public enum TutorialStep
    {
        AimAtGhost,
        PlaceGreenCube,
        PlaceRedCube,
        ClickFakeKey,
        ClickDoorToReset,
        OpenNotebook,
        Rotate,
        Completed
    }


    [SerializeField] private TMP_Text ghostDialogueDisplay;

    [SerializeField] private GameObject greenCube;
    [SerializeField] private GameObject redCube;

    [SerializeField] private GameObject fakeKeyObject;
    [SerializeField] private GameObject realKey;
    [SerializeField] private Transform box;

    [SerializeField] private Image controllerHintImage;
    [SerializeField] private Sprite[] stepControllerSprites = new Sprite[8];

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] sounds = new AudioClip[8];

    public readonly NetworkVariable<TutorialStep> CurrentStep = new(
        TutorialStep.AimAtGhost,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedDialogue = new(
        string.Empty,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private readonly string msgIntro = "<mark=#FFFFFF0F><color=white>Witaj zagubiona duszo. Widzê, ¿e znalaz³eœ/aœ <color=yellow><i>latarkê indukcyjn¹</i></color>. Jest to potê¿ny artefakt który pozwala rozmawiaæ z duchami <color=yellow><i>wielkich kasyniarzy</i></color>. Spróbuj skierowaæ j¹ na mnie i naciœnij spust.</color></mark>";
    private readonly string msgGreenCube = "<mark=#FFFFFF0F><color=white>Wspaniale! Nie by³em pewny czy zdo³asz okie³znaæ tak potê¿ny artefakt. Skoro znasz ju¿ podstawy przenieœ ten <color=green>zielony szeœcian</color> na <color=green>zielon¹ podk³adkê</color>. Wyceluj latark¹ i naciœnij spust, by go podnieœæ/upuœciæ.</color></mark>";
    private readonly string msgRedCube = "<mark=#FFFFFF0F><color=white>Cudownie! Mam dobre przeczucie co do ciebie, teraz przenieœ <color=red>czerwony szeœcian</color> na <color=red>czerwon¹ podk³adkê</color>. By nie musieæ siê gimnastykowaæ mo¿esz manipulowaæ moc¹ latarki u¿ywaj¹c joysticka, by oddalaæ i przybli¿aæ obiekt!</color></mark>";
    private readonly string msgFakeKey = "<mark=#FFFFFF0F><color=white>Niesamowite! Z komody przy drzwiach wy³oni³ siê klucz. Podnieœ go i w³ó¿ do drzwi by siê z t¹d wydostaæ!</color></mark>";
    private readonly string msgDoorReset = "<mark=#FFFFFF0F><color=white>Cholibka, obiekty w tym miejscu potrafi¹ znikaæ! Naszczêœcie zwykle s¹ powi¹zane z innymi i wystarczy ¿e go klikniesz by zresetowaæ ich stan. Spróbuj drzwi wyjœciowe.</color></mark>";
    private readonly string msgOpenNotebook = "<mark=#FFFFFF0F><color=white>Kapitalnie! Teraz twoja latarka mo¿e go zmaterializowaæ w ka¿dej chwili. Kliknij przycisk 2 na kontrolerze, by go otworzyæ.</color></mark>";
    private readonly string msgRotate = "<mark=#FFFFFF0F><color=white>Œwietnie! Mo¿esz te¿ obracaæ siê w miejscu bez krêcenia g³ow¹. U¿yj przycisków 1 lub 4 na kontrolerze, aby wykonaæ obrót.</color></mark>";
    private readonly string msgTakeRealKey = "<mark=#FFFFFF0F><color=green>Rewelacyjnie! Wiêcej ciê ju¿ nie nauczê. Bierz klucz i powodzenia!</color></mark>";

    private Vector3 openLocalOffset = new Vector3(0f, 0f, 0.2f);
    private Vector3 openRotationEuler = Vector3.zero;

    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private Vector3 targetPosition;
    private Quaternion targetRotation;

    private void Awake()
    {
        if (box != null)
        {
            initialPosition = box.localPosition;
            initialRotation = box.localRotation;

            targetPosition = initialPosition + openLocalOffset;
            targetRotation = initialRotation * Quaternion.Euler(openRotationEuler);
        }

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        syncedDialogue.OnValueChanged += OnDialogueChanged;
        CurrentStep.OnValueChanged += OnStepChanged;

        if (ghostDialogueDisplay != null && !syncedDialogue.Value.IsEmpty)
            ghostDialogueDisplay.text = syncedDialogue.Value.ToString();

        ApplyStepEnvironment(CurrentStep.Value);

        if (IsServer && CurrentStep.Value == TutorialStep.AimAtGhost)
        {
            syncedDialogue.Value = msgIntro;
        }
    }

    public override void OnNetworkDespawn()
    {
        syncedDialogue.OnValueChanged -= OnDialogueChanged;
        CurrentStep.OnValueChanged -= OnStepChanged;
    }

    private void OnDialogueChanged(FixedString512Bytes oldVal, FixedString512Bytes newVal)
    {
        if (ghostDialogueDisplay != null) ghostDialogueDisplay.text = newVal.ToString();
    }

    private void OnStepChanged(TutorialStep oldStep, TutorialStep newStep)
    {
        ApplyStepEnvironment(newStep);
    }

    private void ApplyStepEnvironment(TutorialStep step)
    {
        UpdateControllerHint(step);

        SetItemActive(greenCube, step >= TutorialStep.PlaceGreenCube);
        SetItemActive(redCube, step >= TutorialStep.PlaceRedCube);

        if (fakeKeyObject != null) SetItemActive(fakeKeyObject, step == TutorialStep.ClickFakeKey);

        if (box != null)
        {
            bool isOpen = step >= TutorialStep.ClickFakeKey;
            box.localPosition = isOpen ? targetPosition : initialPosition;
            box.localRotation = isOpen ? targetRotation : initialRotation;
        }

        if (realKey != null)
        {
            bool showKey = step >= TutorialStep.OpenNotebook;
            SetItemActive(realKey, showKey);
            if (step < TutorialStep.Completed)
            {
                if (realKey.TryGetComponent<GrabbableObject>(out var grabbable))
                {
                    grabbable.enabled = false;
                }
            }
        }
    }

    private void UpdateControllerHint(TutorialStep step)
    {
        if (controllerHintImage == null) return;

        int index = (int)step;
        Sprite targetSprite = (stepControllerSprites != null && index >= 0 && index < stepControllerSprites.Length)
            ? stepControllerSprites[index]
            : null;

        if (targetSprite != null)
        {
            controllerHintImage.sprite = targetSprite;
            controllerHintImage.enabled = true;
        }
        else
        {
            // Ukrywa obrazek, jeœli dla danego kroku (np. Completed) nie przypisano grafiki
            controllerHintImage.enabled = false;
        }
    }

    public void DisplayRiddle()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.AimAtGhost) return;

        syncedDialogue.Value = msgIntro;

        PlaySound(0);
    }

    public void OnGhostClicked()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.AimAtGhost) return;

        CurrentStep.Value = TutorialStep.PlaceGreenCube;
        syncedDialogue.Value = msgGreenCube;

        PlaySound(1);
    }

    public void OnGreenPadPlaced()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.PlaceGreenCube) return;

        CurrentStep.Value = TutorialStep.PlaceRedCube;
        syncedDialogue.Value = msgRedCube;

        PlaySound(2);
    }

    public void OnRedPadPlaced()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.PlaceRedCube) return;

        CurrentStep.Value = TutorialStep.ClickFakeKey;
        syncedDialogue.Value = msgFakeKey;

        PlaySound(3);
    }

    public void OnFakeKeyClicked()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.ClickFakeKey) return;

        if (fakeKeyObject != null) fakeKeyObject.SetActive(false);

        CurrentStep.Value = TutorialStep.ClickDoorToReset;
        syncedDialogue.Value = msgDoorReset;

        PlaySound(4);
    }

    public void OnDoorClickedForReset()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.ClickDoorToReset) return;

        CurrentStep.Value = TutorialStep.OpenNotebook;
        syncedDialogue.Value = msgOpenNotebook;

        PlaySound(5);
    }

    public void OnNotebookOpenedByPlayer()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.OpenNotebook) return;

        CurrentStep.Value = TutorialStep.Rotate;
        syncedDialogue.Value = msgRotate;

        PlaySound(6);
    }

    public void OnRotatedByPlayer()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.Rotate) return;

        CurrentStep.Value = TutorialStep.Completed;
        syncedDialogue.Value = msgTakeRealKey;

        PlaySound(7);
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