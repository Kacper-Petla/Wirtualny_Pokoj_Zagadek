using TMPro;
using Unity.Netcode;
using UnityEngine;

public class StatsDisplay : NetworkBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text statsText;

    [SerializeField] private ParticleSystem[] celebrationParticles = new ParticleSystem[3];
    [SerializeField] private AudioSource celebrationAudioSource;
    [SerializeField] private AudioClip celebrationClip;

    private string textFormat = "Uciek³eœ/aœ z kasyna \nw czasie:\n<b>{0}</b>\n\nUdzielaj¹c tylko:\n<color=red>{1} odpowiedzi.</color>";

    private bool hasTriggeredEffects = false;

    private void Awake()
    {
        if (celebrationParticles != null)
        {
            foreach (var ps in celebrationParticles)
            {
                if (ps != null)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.gameObject.SetActive(false);
                }
            }
        }
    }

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
        if (GameManager.Instance != null)
        {
            float totalSeconds = GameManager.Instance.StopAndGetGameTime();
            UpdateDisplay(totalSeconds, GameManager.Instance.WrongAnswersCount.Value);
        }

        PlayCelebrationEffects();
    }

    private void PlayCelebrationEffects()
    {
        if (hasTriggeredEffects) return;
        hasTriggeredEffects = true;

        if (celebrationParticles != null)
        {
            foreach (var ps in celebrationParticles)
            {
                if (ps != null)
                {
                    ps.gameObject.SetActive(true);
                    ps.Play(true);
                }
            }
        }

        if (celebrationAudioSource != null)
        {
            if (celebrationClip != null)
            {
                celebrationAudioSource.PlayOneShot(celebrationClip);
            }
            else
            {
                celebrationAudioSource.Play();
            }
        }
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

        int totalSecs = Mathf.FloorToInt(Mathf.Max(0f, totalSeconds));
        int hours = totalSecs / 3600;
        int minutes = (totalSecs % 3600) / 60;
        int seconds = totalSecs % 60;

        string formattedTime = $"{hours:00}:{minutes:00}:{seconds:00}";
        string formattedErrors = FormatWrongAnswersGenitive(wrongAnswers);

        statsText.text = string.Format(textFormat, formattedTime, formattedErrors);
    }

    private string FormatWrongAnswersGenitive(int count)
    {
        string label = count == 1 ? "b³êdnej" : "b³êdnych";
        return $"<b>{count}</b> {label}";
    }
}
