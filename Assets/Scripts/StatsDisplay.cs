using TMPro;
using Unity.Netcode;
using UnityEngine;

public class StatsDisplay : NetworkBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text statsText;

    [SerializeField] private string textFormat = "Liczba b³êdnych odpowiedzi: <b>{0}</b>";

    private void Awake()
    {
        if (statsText == null)
        {
            statsText = GetComponent<TMP_Text>();
        }
    }

    public override void OnNetworkSpawn()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.WrongAnswersCount.OnValueChanged += HandleWrongAnswersChanged;
        }

        RefreshStats();
    }

    public override void OnNetworkDespawn()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.WrongAnswersCount.OnValueChanged -= HandleWrongAnswersChanged;
        }
    }

    private void HandleWrongAnswersChanged(int oldVal, int newVal)
    {
        UpdateDisplay(newVal);
    }

    public void RefreshStats()
    {
        int count = GameManager.Instance != null ? GameManager.Instance.WrongAnswersCount.Value : 0;
        UpdateDisplay(count);
    }

    private void UpdateDisplay(int count)
    {
        if (statsText == null) return;
        statsText.text = string.Format(textFormat, count);
    }
}
