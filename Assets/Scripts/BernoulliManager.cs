using System;
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class BernoulliManager : NetworkBehaviour
{
    [Serializable]
    public struct BernoulliDataSet
    {
        [TextArea(2, 4)]
        public string ghostSpeech;
        public string valN;      // Slot 0: n (np. "4")
        public string valK;      // Slot 1: k (np. "3")
        public string valP;      // Slot 2: p (np. "1/37")
        public string valQ;      // Slot 3: q (np. "36/37")
        public string[] distractors; // 6 fa³szywych wartoœci
    }

    [Header("Ghost & Dialogue")]
    [SerializeField] private TMP_Text ghostDialogueText;
    [SerializeField] private TMP_Text feedbackText;

    [Header("Formula Sockets (Tablica ze wzorem)")]
    [Tooltip("Slot 0 = n, Slot 1 = k, Slot 2 = p, Slot 3 = q")]
    [SerializeField] private BernoulliCardSocket[] formulaSockets = new BernoulliCardSocket[4];

    [Header("Table Cards (10 kart na stoliku)")]
    [SerializeField] private BernoulliCard[] tableCards = new BernoulliCard[10];

    [SerializeField] private DoorItem keyItem;

    [Header("R_Audio")]
    [SerializeField] private AudioSource r_audioSource;
    [SerializeField] private AudioClip[] sounds = new AudioClip[3];

    private readonly BernoulliDataSet[] datasets = new BernoulliDataSet[]
     {
        /*new BernoulliDataSet
        {
            ghostSpeech = "Obstawiam zawsze moj¹ szczêœliw¹ <b>siódemkê</b> w ruletce (1 z 37 liczb). Jeœli wypadnie dok³adnie <b>3 razy w 4 spinach</b>, bêdê wolny...\n" +
                          "Uzupe³nij schemat Bernoulliego na tablicy kartami ze sto³u.",
            valN = "4", valK = "3", valP = "1/37", valQ = "36/37",
            distractors = new string[] { "5", "2", "1", "7", "35/37", "1/38" }
        },
        new BernoulliDataSet
        {
            ghostSpeech = "Stawiam na czerwone w ruletce (18 z 37 pól). Wygram, gdy czerwone padnie dok³adnie <b>2 razy w 3 zakrêceniach</b>...\n" +
                          "Uzupe³nij schemat Bernoulliego na tablicy kartami ze sto³u.",
            valN = "3", valK = "2", valP = "18/37", valQ = "19/37",
            distractors = new string[] { "4", "1", "1/37", "36/37", "18/36", "2/3" }
        },
        new BernoulliDataSet
        {
            ghostSpeech = "Obstawiam pierwsz¹ dwunastkê w ruletce (12 z 37 liczb). Uwolniê siê, jeœli trafi dok³adnie <b>2 razy w 5 spinach</b>...\n" +
                          "Uzupe³nij schemat Bernoulliego na tablicy kartami ze sto³u.",
            valN = "5", valK = "2", valP = "12/37", valQ = "25/37",
            distractors = new string[] { "3", "4", "12", "12/36", "24/37", "1/12" }
        },
        new BernoulliDataSet
        {
            ghostSpeech = "Gram na parzyste w ruletce (18 z 37 pól, zero siê nie liczy). Wygram, gdy parzysta padnie dok³adnie <b>4 razy w 6 zakrêceniach</b>...\n" +
                          "Uzupe³nij schemat Bernoulliego na tablicy kartami ze sto³u.",
            valN = "6", valK = "4", valP = "18/37", valQ = "19/37",
            distractors = new string[] { "2", "5", "18/36", "1/2", "4/6", "36/37" }
        },
        */new BernoulliDataSet
        {
            ghostSpeech = "K³adê ¿eton na róg czterech liczb w ruletce (4 z 37 pól). Z³amiesz kl¹twê, jeœli wygram dok³adnie <b>2 razy w 4 spinach</b>...\n" +
                          "Uzupe³nij schemat Bernoulliego na tablicy kartami ze sto³u.",
            valN = "4", valK = "2", valP = "4/37", valQ = "33/37",
            distractors = new string[] { "3", "1", "4/36", "32/37", "1/4", "36/37" }
        }
     };

    public readonly NetworkVariable<bool> IsPuzzleCompleted = new(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<int> selectedIndex = new(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedSpeech = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    private readonly NetworkVariable<FixedString512Bytes> syncedFeedback = new(
        string.Empty, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
    );

    bool introduced = false;

    public override void OnNetworkSpawn()
    {
        syncedSpeech.OnValueChanged += (o, n) => { if (ghostDialogueText != null) ghostDialogueText.text = n.ToString(); };
        syncedFeedback.OnValueChanged += (o, n) => { if (feedbackText != null) feedbackText.text = n.ToString(); };
        IsPuzzleCompleted.OnValueChanged += HandleCompletedChanged;

        ApplyRewardState(IsPuzzleCompleted.Value);

        if (ghostDialogueText != null && !syncedSpeech.Value.IsEmpty)
            ghostDialogueText.text = syncedSpeech.Value.ToString();

        if (feedbackText != null && !syncedFeedback.Value.IsEmpty)
            feedbackText.text = syncedFeedback.Value.ToString();

        if (IsServer)
        {
            InitPuzzle();
        }
    }

    private void InitPuzzle()
    {
        int chosen = UnityEngine.Random.Range(0, datasets.Length);
        selectedIndex.Value = chosen;

        var d = datasets[chosen];
        syncedSpeech.Value = d.ghostSpeech;
        syncedFeedback.Value = "";

        //PlaySound(0);

        Debug.Log($"[Bernoulli] N: {d.valN}, K: {d.valK}, P: {d.valP}, Q: {d.valQ},");

        // Przygotowanie 10 wartoœci: 4 poprawne + 6 losowych dystraktorów
        List<string> pool = new List<string> { d.valN, d.valK, d.valP, d.valQ };
        pool.AddRange(d.distractors);

        // Tasowanie losowe (Fisher-Yates)
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int r = UnityEngine.Random.Range(0, i + 1);
            string tmp = pool[i];
            pool[i] = pool[r];
            pool[r] = tmp;
        }

        // Przypisanie do fizycznych kart na stoliku
        for (int i = 0; i < tableCards.Length && i < pool.Count; i++)
        {
            if (tableCards[i] != null)
            {
                tableCards[i].SetLabel(pool[i]);
            }
        }
    }

    public void OnGhostClicked()
    {
        if (IsPuzzleCompleted.Value) return;

        if (!introduced)
        {
            syncedFeedback.Value = "<mark=#FFFFFF0F>Podstaw zmienne do wzoru i daj mi znaæ bym móg³ go sprawdziæ.</mark>";
            PlaySound(0);

            introduced = true;

            return;
        }


        var d = datasets[selectedIndex.Value];

        bool nOk = formulaSockets[0] != null && formulaSockets[0].CurrentValue == d.valN;
        bool kOk = formulaSockets[1] != null && formulaSockets[1].CurrentValue == d.valK;
        bool pOk = formulaSockets[2] != null && formulaSockets[2].CurrentValue == d.valP;
        bool qOk = formulaSockets[3] != null && formulaSockets[3].CurrentValue == d.valQ;

        if (nOk && kOk && pOk && qOk)
        {
            IsPuzzleCompleted.Value = true;
            syncedFeedback.Value = "<mark=#FFFFFF0F><color=green>Wzór poprawny! Oto twoja nagroda.</color></mark>";
            PlaySound(1);
        }
        else
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RegisterWrongAnswer();
            }

            ResetAllCards();
            syncedFeedback.Value = "<mark=#FFFFFF0F><color=red>B³êdny wzór, karty wracaj¹ na stó³.</color></mark>";
            PlaySound(2);
        }
    }


    public void ResetAllCards()
    {
        if (IsPuzzleCompleted.Value) return;

        foreach (var s in formulaSockets)
        {
            if (s != null && s.IsOccupied.Value)
            {
                s.EjectCard();
            }
        }

        foreach (var c in tableCards)
        {
            if (c != null)
            {
                c.ResetToOrigin();
            }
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