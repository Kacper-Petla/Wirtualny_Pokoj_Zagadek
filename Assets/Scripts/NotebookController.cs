using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class NotebookController : NetworkBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text contentText;
    [SerializeField] private Image hintImageDisplay;
    [SerializeField] private TMP_Text pageCounterText;

    private readonly List<RoomHintPage> currentPages = new();

    public readonly NetworkVariable<int> LoadedRoomIndex = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<int> CurrentPageIndex = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public override void OnNetworkSpawn()
    {
        LoadedRoomIndex.OnValueChanged += OnLoadedRoomChanged;
        CurrentPageIndex.OnValueChanged += OnPageIndexChanged;

        // Odtworzenie stron od razu po do³¹czeniu do sesji (równie¿ dla late-joinerów)
        if (LoadedRoomIndex.Value >= 0)
        {
            ApplyRoomHintsLocal(LoadedRoomIndex.Value);
        }
        else
        {
            UpdateDisplay();
        }
    }

    public override void OnNetworkDespawn()
    {
        LoadedRoomIndex.OnValueChanged -= OnLoadedRoomChanged;
        CurrentPageIndex.OnValueChanged -= OnPageIndexChanged;
    }

    /// <summary>
    /// Wywo³ywane przez GameManager po wejœciu do pokoju.
    /// </summary>
    public void LoadRoomHints(RoomHintPage[] pages)
    {
        if (!IsServer) return;

        int roomIdx = GameManager.Instance != null ? GameManager.Instance.CurrentRoomIndex.Value : -1;

        CurrentPageIndex.Value = 0;

        // Wymuszenie odœwie¿enia nawet jeœli indeks pokoju by³ taki sam
        if (LoadedRoomIndex.Value == roomIdx)
        {
            ApplyRoomHintsLocal(roomIdx);
            SyncRoomHintsClientRpc(roomIdx);
        }
        else
        {
            LoadedRoomIndex.Value = roomIdx;
        }
    }

    [ClientRpc]
    private void SyncRoomHintsClientRpc(int roomIdx)
    {
        if (IsServer) return;
        ApplyRoomHintsLocal(roomIdx);
    }

    private void OnLoadedRoomChanged(int oldRoomIdx, int newRoomIdx)
    {
        ApplyRoomHintsLocal(newRoomIdx);
    }

    private void ApplyRoomHintsLocal(int roomIdx)
    {
        currentPages.Clear();

        if (GameManager.Instance != null && roomIdx >= 0)
        {
            RoomController room = GameManager.Instance.GetRoom(roomIdx);
            if (room != null && room.HintPages != null)
            {
                currentPages.AddRange(room.HintPages);
            }
        }

        UpdateDisplay();
    }

    public void NextPage() => RequestChangePage(1);
    public void PreviousPage() => RequestChangePage(-1);

    private void RequestChangePage(int step)
    {
        if (!IsServer)
        {
            return;
        }

        ApplyPageChange(step);
    }

    private void ApplyPageChange(int step)
    {
        if (currentPages.Count <= 0) return;

        int newIdx = CurrentPageIndex.Value + step;
        if (newIdx >= currentPages.Count) newIdx = 0;
        if (newIdx < 0) newIdx = currentPages.Count - 1;

        CurrentPageIndex.Value = newIdx;
    }

    private void OnPageIndexChanged(int oldIdx, int newIdx)
    {
        UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        if (currentPages.Count == 0)
        {
            if (titleText != null) titleText.text = "NOTATNIK";
            if (contentText != null)
            {
                contentText.gameObject.SetActive(true);
                contentText.text = "<color=#888888>Brak wpisów dla tego pokoju...</color>";
            }
            if (hintImageDisplay != null) hintImageDisplay.gameObject.SetActive(false);
            if (pageCounterText != null) pageCounterText.text = "0 / 0";
            return;
        }

        int idx = Mathf.Clamp(CurrentPageIndex.Value, 0, currentPages.Count - 1);
        RoomHintPage currentPage = currentPages[idx];

        if (titleText != null) titleText.text = currentPage.hintTitle;
        if (pageCounterText != null) pageCounterText.text = $"{idx + 1} / {currentPages.Count}";

        if (currentPage.HasImage)
        {
            if (contentText != null) contentText.gameObject.SetActive(false);

            if (hintImageDisplay != null)
            {
                hintImageDisplay.gameObject.SetActive(true);
                hintImageDisplay.sprite = currentPage.hintImage;
                hintImageDisplay.preserveAspect = true;
            }
        }
        else
        {
            if (hintImageDisplay != null) hintImageDisplay.gameObject.SetActive(false);

            if (contentText != null)
            {
                contentText.gameObject.SetActive(true);
                contentText.text = currentPage.content;
            }
        }
    }
}