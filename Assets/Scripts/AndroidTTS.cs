using UnityEngine;

public class AndroidTTS : MonoBehaviour
{
#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject tts;
    private AndroidJavaObject activity;
#endif

    private bool isInitialized = false;

    void Start()
    {
        InitTTS();
    }

    public void InitTTS()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            AndroidJavaClass unityPlayer =
                new AndroidJavaClass("com.unity3d.player.UnityPlayer");

            activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");

            tts = new AndroidJavaObject(
                "android.speech.tts.TextToSpeech",
                activity,
                new TTSInitListener(this)
            );
        }
        catch (System.Exception e)
        {
            Debug.LogError("初始化 Android TTS 失败: " + e.Message);
        }
#else
        Debug.Log("当前不是安卓真机环境，TTS 不会播放");
#endif
    }

    public void Speak(string text)
    {
        if (string.IsNullOrEmpty(text))
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!isInitialized || tts == null)
        {
            Debug.LogWarning("TTS 尚未初始化完成");
            return;
        }

        try
        {
            tts.Call<int>(
                "speak",
                text,
                0,
                null,
                "tts_" + Time.time
            );
        }
        catch (System.Exception e)
        {
            Debug.LogError("TTS 播放失败: " + e.Message);
        }
#else
        Debug.Log("TTS Speak: " + text);
#endif
    }

    public void SetInitialized(bool value)
    {
        isInitialized = value;

#if UNITY_ANDROID && !UNITY_EDITOR
        if (isInitialized && tts != null)
        {
            try
            {
                AndroidJavaClass localeClass =
                    new AndroidJavaClass("java.util.Locale");

                AndroidJavaObject chinaLocale =
                    localeClass.GetStatic<AndroidJavaObject>("CHINA");

                tts.Call<int>("setLanguage", chinaLocale);
                tts.Call<int>("setSpeechRate", 1.0f);
                tts.Call<int>("setPitch", 1.0f);

                Debug.Log("Android TTS 初始化完成");
            }
            catch (System.Exception e)
            {
                Debug.LogError("设置 TTS 语言失败: " + e.Message);
            }
        }
#endif
    }

    void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (tts != null)
        {
            tts.Call("stop");
            tts.Call("shutdown");
            tts.Dispose();
            tts = null;
        }
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private class TTSInitListener : AndroidJavaProxy
    {
        private AndroidTTS androidTTS;

        public TTSInitListener(AndroidTTS tts)
            : base("android.speech.tts.TextToSpeech$OnInitListener")
        {
            androidTTS = tts;
        }

        public void onInit(int status)
        {
            AndroidJavaClass ttsClass =
                new AndroidJavaClass("android.speech.tts.TextToSpeech");

            int success = ttsClass.GetStatic<int>("SUCCESS");

            if (status == success)
            {
                androidTTS.SetInitialized(true);
            }
            else
            {
                Debug.LogError("Android TTS 初始化失败，status: " + status);
            }
        }
    }
#endif
}