using UnityEngine;
using System;
using System.Diagnostics;
using TMPro;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI taskText;
    [SerializeField] private Slider fireVolumeSlider;
    [SerializeField] private Slider rainVolumeSlider;
    [SerializeField] private GameObject fullscreenButton;
    [Header("Pause/Resume")]
    [SerializeField] private Image pauseResumeImage;
    [SerializeField] private GameObject pausedPanel;
    [SerializeField] private Sprite pauseSprite;
    [SerializeField] private Sprite resumeSprite;
    [Header("Comfirmation Menu")]
    [SerializeField] private AlertMenuResetController comfirmationMenu;

    private bool timerStarted = false;
    private float currentTimer;
    private SessionData currentSession;

    private static bool? ttAvailable = null;
    private static bool TtAvailable
    {
        get
        {
            if (ttAvailable == null)
            {
                if (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer)
                {
                    ttAvailable = false;
                }
                else
                {
                    try
                    {
                        using (var p = new Process())
                        {
                            bool isWindows = Application.platform == RuntimePlatform.WindowsPlayer ||
                                             Application.platform == RuntimePlatform.WindowsEditor;
                            string check = isWindows ? "where tt" : "which tt";
                            p.StartInfo = TtStartInfo(check);
                            p.Start();
                            p.WaitForExit(2000);
                            ttAvailable = p.ExitCode == 0;
                        }
                    }
                    catch { ttAvailable = false; }
                }
            }
            return ttAvailable.Value;
        }
    }

    private void OnEnable()
    {
        if (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer)
        {
            fullscreenButton.SetActive(false);
        }

        fireVolumeSlider.value = AudioManager.Instance.GetAudioVolume(AudioType.FIRE);
        rainVolumeSlider.value = AudioManager.Instance.GetAudioVolume(AudioType.RAIN);
    }

    public void StartTimer(float _time, string _taskName)
    {
        currentSession = new SessionData();
        currentSession.Name = _taskName;
        currentSession.SetDate(DateTime.Now);
        currentSession.Duration = _time;

        timerStarted = true;
        taskText.text = _taskName;
        currentTimer = _time * 60.0f;
        pauseResumeImage.sprite = pauseSprite;
        pausedPanel.SetActive(false);

        if (TtAvailable)
        {
            RunTt($"+{FormatTtDuration(_time)} {_taskName}");
        }
    }

    public void EndSession()
    {
        if (TtAvailable)
            RunTtStop();

        timerStarted = false;
        timerText.text = "0";
        AudioManager.Instance.PlayAudio(AudioType.TIMER_OUT);
        MenuManager.Instance.TurnMenuOff(MenuIndexes.Main, MenuIndexes.Setup, true);

        GameManager.Instance.SaveData.Sessions.Add(currentSession);
        GameManager.Instance.SaveData.Save();

        currentTimer = 0.0f;
    }

    private void OnApplicationQuit()
    {
        if (timerStarted && TtAvailable)
            RunTtStop();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (Screen.fullScreen)
                FullscreenButton();
            else
                QuitButton();
        }
        else if (Input.GetKeyDown(KeyCode.P))
        {
            PauseResumeButton();
        }
        else if (Input.GetKeyDown(KeyCode.F))
        {
            FullscreenButton();
        }

        timeText.text = DateTime.Now.ToString("hh:mm tt");

        if (!timerStarted) return;
        currentTimer -= Time.deltaTime;

        TimeSpan timeSpan = TimeSpan.FromSeconds(currentTimer);
        string formattedTimer;
        if (timeSpan.Hours >= 1)
            formattedTimer = string.Format("{0:00}:{1:00}:{2:00}", timeSpan.Hours, timeSpan.Minutes, timeSpan.Seconds);
        else
            formattedTimer = string.Format("{0:00}:{1:00}", timeSpan.Minutes, timeSpan.Seconds);

        timerText.text = formattedTimer;

        if (currentTimer <= 0)
            EndSession();
    }

    public void FullscreenButton()
    {
        Screen.fullScreen = !Screen.fullScreen;
    }

    public void PauseResumeButton()
    {
        timerStarted = !timerStarted;
        if (timerStarted)
        {
            pausedPanel.SetActive(false);
            pauseResumeImage.sprite = pauseSprite;
        }
        else
        {
            pausedPanel.SetActive(true);
            pauseResumeImage.sprite = resumeSprite;
        }
    }

    public void QuitButton()
    {
        comfirmationMenu.SetupDialog("Are you sure you want to stop the session?",
        () =>
        {
            MenuManager.Instance.TurnMenuOff(MenuIndexes.AlertReset, MenuIndexes.Setup, true);
            Time.timeScale = 1.0f;
        },
        () =>
        {
            if (TtAvailable)
                RunTtStop();

            MenuManager.Instance.TurnMenuOff(MenuIndexes.AlertReset, MenuIndexes.Main, true);
            Time.timeScale = 1.0f;
        });

        MenuManager.Instance.TurnMenuOff(MenuIndexes.Main, MenuIndexes.AlertReset, true);
        Time.timeScale = 0.0f;
    }

    public void FireButton()
    {
        if (GameManager.Instance.FirePlaying)
        {
            AudioManager.Instance.StopAudio(AudioType.FIRE, true);
        }
        else
        {
            AudioManager.Instance.PlayAudio(AudioType.FIRE, true);
            SetFireVolume();
        }
        GameManager.Instance.FirePlaying = !GameManager.Instance.FirePlaying;
    }

    public void SetFireVolume()
    {
        AudioManager.Instance.SetAudioVolume(AudioType.FIRE, fireVolumeSlider.value);
    }

    public void RainButton()
    {
        if (GameManager.Instance.RainPlaying)
        {
            AudioManager.Instance.StopAudio(AudioType.RAIN, true);
        }
        else
        {
            AudioManager.Instance.PlayAudio(AudioType.RAIN, true);
            SetRainVolume();
        }
        GameManager.Instance.RainPlaying = !GameManager.Instance.RainPlaying;
    }

    public void SetRainVolume()
    {
        AudioManager.Instance.SetAudioVolume(AudioType.RAIN, rainVolumeSlider.value);
    }

    private void RunTtStop()
    {
        try
        {
            using (var p = new Process())
            {
                p.StartInfo = TtStartInfo("tt status --short");
                p.Start();
                string output = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit(2000);
                if (p.ExitCode != 0 || string.IsNullOrEmpty(output)) return;
                int start = output.IndexOf('"') + 1;
                int end = output.IndexOf('"', start);
                string active = end > start ? output.Substring(start, end - start) : null;
                if (active == currentSession.Name)
                    RunTt("stop");
            }
        }
        catch { }
    }

    private static void RunTt(string args)
    {
        try
        {
            using (var p = new Process())
            {
                UnityEngine.Debug.Log($"[tt] running: tt {args}");
                p.StartInfo = TtStartInfo($"tt {args}");
                p.Start();
            }
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogWarning($"[tt] {ex.Message}");
        }
    }

    private static ProcessStartInfo TtStartInfo(string command)
    {
        bool isWindows = Application.platform == RuntimePlatform.WindowsPlayer ||
                         Application.platform == RuntimePlatform.WindowsEditor;
        return new ProcessStartInfo
        {
            FileName = isWindows ? "cmd.exe" : "/bin/sh",
            Arguments = isWindows ? $"/c {command}" : $"-c \"{command}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
    }

    private static string FormatTtDuration(float minutes)
    {
        int total = Mathf.RoundToInt(minutes);
        int h = total / 60;
        int m = total % 60;

        if (h > 0 && m > 0) return $"{h}h{m}m";
        if (h > 0) return $"{h}h";
        return $"{m}m";
    }
}