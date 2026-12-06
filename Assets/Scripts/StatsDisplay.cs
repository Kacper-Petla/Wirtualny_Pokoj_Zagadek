using TMPro;
using Unity.Netcode;
using UnityEngine;

public class StatsDisplay : NetworkBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text statsText;

    private string textFormat = "Czas gry: <b>{0}</b>\n<color=red>B³êdne odpowiedzi: <b>{1}</b></color>";

    private void OnEnable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.FinalGameTime.OnValueChanged += OnFinalTimeChanged;
            GameManager.Instance.WrongAnswersCount.OnValueChanged += OnWrongAnswersChanged;
        }
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.FinalGameTime.OnValueChanged -= OnFinalTimeChanged;
            GameManager.Instance.WrongAnswersCount.OnValueChanged -= OnWrongAnswersChanged;
        }
    }

    public void FinishAndDisplayStats()
    {
        if (GameManager.Instance == null) return;

        float totalSeconds = GameManager.Instance.StopAndGetGameTime();
        UpdateDisplay(totalSeconds, GameManager.Instance.WrongAnswersCount.Value);
    }

    private void OnFinalTimeChanged(float oldTime, float newTime)
    {
        int errors = GameManager.Instance != null ? GameManager.Instance.WrongAnswersCount.Value : 0;
        UpdateDisplay(newTime, errors);
    }

    private void OnWrongAnswersChanged(int oldErrors, int newErrors)
    {
        float time = GameManager.Instance != null ? GameManager.Instance.FinalGameTime.Value : 0f;
        UpdateDisplay(time, newErrors);
    }

    private void UpdateDisplay(float totalSeconds, int wrongAnswers)
    {
        if (statsText == null) return;

        int minutes = Mathf.FloorToInt(totalSeconds / 60f);
        int seconds = Mathf.FloorToInt(totalSeconds % 60f);
        string formattedTime = $"{minutes:00}:{seconds:00}";

        statsText.text = string.Format(textFormat, formattedTime, wrongAnswers);
    }
}
