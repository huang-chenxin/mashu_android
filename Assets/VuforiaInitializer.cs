using UnityEngine;
using Vuforia;
using UnityEngine.UI;

public class VuforiaInitializer : MonoBehaviour
{
    [Header("UI显示")]
    public Text uiDebugText; // 拖入你场景中的 Text 组件

    void Start()
    {
        // 注册 Vuforia 启动完成后的回调
        VuforiaApplication.Instance.OnVuforiaStarted += OnVuforiaStarted;
        UpdateUIDebug("等待 Vuforia 启动...");
    }

    private void OnVuforiaStarted()
    {
        // 1. 尝试设置最大追踪数量为 8
        VuforiaBehaviour.Instance.SetMaximumSimultaneousTrackedImages(8);

        // 2. 获取当前实际生效的值
        int currentMax = VuforiaConfiguration.Instance.Vuforia.MaxSimultaneousImageTargets;

        // 3. 组织信息
        string info = $"\n>>> [Vuforia 状态]\n" +
                      $"目标设置数量: 8\n" +
                      $"实际生效数量: {currentMax}\n" +
                      $"设备型号: {SystemInfo.deviceModel}\n" +
                      $"时间: {System.DateTime.Now:HH:mm:ss}";

        UpdateUIDebug(info);

        // 如果实际生效数量还是少于目标，给一个警告提示
        if (currentMax < 8)
        {
            UpdateUIDebug("\n警告: 硬件可能限制了最大追踪数！", true);
        }
    }

    private void UpdateUIDebug(string msg, bool isError = false)
    {
        Debug.Log(msg);
        if (uiDebugText != null)
        {
            // 如果是错误，可以用颜色标识
            if (isError)
                uiDebugText.text += $"<color=red>{msg}</color>\n";
            else
                uiDebugText.text += msg + "\n";
        }
    }

    void OnDestroy()
    {
        if (VuforiaApplication.Instance != null)
            VuforiaApplication.Instance.OnVuforiaStarted -= OnVuforiaStarted;
    }
}