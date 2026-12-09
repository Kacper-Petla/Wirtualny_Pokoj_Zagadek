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
        AimAtGhost = 0,
        OpenNotebook = 1,
        Rotate = 2,
        PlaceGreenCube = 3,
        PlaceRedCube = 4,
        ClickFakeKey = 5,
        ClickDoorToReset = 6,
        Completed = 7
    }


    [SerializeField] private TMP_Text ghostDialogueDisplay;
    [SerializeField] private TMP_Text ghostFaceDisplay;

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

    private string[] stepGhostFaces = new string[8]
    {
        "| |\nU",
        "| |\nU",
        "| |\nU",
        "| |\nU",
        "| |\nU",
        "| |\nU",
        "oo\nO",
        "| |\nU",
    };

    private readonly string msgIntro = "<mark=#FFFFFF0F><color=white>Witaj zagubiona duszo. Widzę, że znalazłeś/aś <color=yellow><i>latarkę indukcyjną</i></color>. Pozwala ona rozmawiać z duchami <color=yellow><i>wielkich kasyniarzy</i></color>. Skieruj ją na mnie i naciśnij <color=yellow><i>spust</i></color>.</color></mark>";
    private readonly string msgOpenNotebook = "<mark=#FFFFFF0F><color=white>Wspaniale! Twoja latarka potrafi też przywołać <color=yellow><i>notatnik wiedzy</i></color>, w którym pojawią się wskazówki do zagadek. Naciśnij <color=yellow><i>przycisk 2</i></color> na kontrolerze, by go otworzyć.</color></mark>";
    private readonly string msgRotate = "<mark=#FFFFFF0F><color=white>Kapitalnie! Latarka pozwala ci też manipulować przestrzenią. Użyj <color=yellow><i>przycisków 1 lub 4</i></color> na kontrolerze, aby obrócić pokój.</color></mark>";
    private readonly string msgGreenCube = "<mark=#FFFFFF0F><color=white>Świetnie! Skoro znasz już podstawy, przenieś ten <color=green>zielony sześcian</color> na <color=green>zieloną podkładkę</color>. Wyceluj latarką i naciśnij <color=yellow><i>spust</i></color>, by go podnieść i upuścić.</color></mark>";
    private readonly string msgRedCube = "<mark=#FFFFFF0F><color=white>Cudownie! Teraz przenieś <color=red>czerwony sześcian</color> na <color=red>czerwoną podkładkę</color>. Użyj <color=yellow><i>joysticka</i></color> na kontrolerze, aby oddalać i przybliżać trzymany obiekt!</color></mark>";
    private readonly string msgFakeKey = "<mark=#FFFFFF0F><color=white>Niesamowite! Z komody przy drzwiach wyłonił się klucz. Podnieś go, aby wydostać się z tego pokoju!</color></mark>";
    private readonly string msgDoorReset = "<mark=#FFFFFF0F><color=white>Cholibka, obiekty w tym miejscu potrafią znikać! Na szczęście często są powiązane z <b>drzwiami</b> lub <b>dzwonkami</b> i wystarczy taki obiekt kliknąć, by przywrócić ich pozycję. Spróbuj kliknąć <b>drzwi wyjściowe</b>.</color></mark>";
    private readonly string msgTakeRealKey = "<mark=#FFFFFF0F><color=green>Rewelacyjnie! Więcej cię już nie nauczę. Bierz klucz i powodzenia!</color></mark>";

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
        UpdateGhostFace(step);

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
            bool showKey = step >= TutorialStep.Completed;
            SetItemActive(realKey, showKey);
        }
    }

    private void UpdateGhostFace(TutorialStep step)
    {
        if (ghostFaceDisplay == null) return;

        int index = (int)step;
        if (stepGhostFaces != null && index >= 0 && index < stepGhostFaces.Length)
        {
            ghostFaceDisplay.text = stepGhostFaces[index];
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

        CurrentStep.Value = TutorialStep.OpenNotebook;
        syncedDialogue.Value = msgOpenNotebook;
        PlaySound(1);
    }

    public void OnNotebookOpenedByPlayer()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.OpenNotebook) return;

        CurrentStep.Value = TutorialStep.Rotate;
        syncedDialogue.Value = msgRotate;
        PlaySound(2);
    }

    public void OnRotatedByPlayer()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.Rotate) return;

        CurrentStep.Value = TutorialStep.PlaceGreenCube;
        syncedDialogue.Value = msgGreenCube;
        PlaySound(3);
    }

    public void OnGreenPadPlaced()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.PlaceGreenCube) return;

        CurrentStep.Value = TutorialStep.PlaceRedCube;
        syncedDialogue.Value = msgRedCube;
        PlaySound(4);
    }

    public void OnRedPadPlaced()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.PlaceRedCube) return;

        CurrentStep.Value = TutorialStep.ClickFakeKey;
        syncedDialogue.Value = msgFakeKey;
        PlaySound(5);
    }

    public void OnFakeKeyClicked()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.ClickFakeKey) return;

        if (fakeKeyObject != null) SetItemActive(fakeKeyObject, false);

        CurrentStep.Value = TutorialStep.ClickDoorToReset;
        syncedDialogue.Value = msgDoorReset;
        PlaySound(6);
    }

    public void OnDoorClickedForReset()
    {
        if (!IsServer || CurrentStep.Value != TutorialStep.ClickDoorToReset) return;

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