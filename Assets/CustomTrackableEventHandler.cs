using UnityEngine;
using Vuforia;           // 必须引入，以使用Vuforia的API
using UnityEngine.UI;    // 必须引入，以便操作UI文本

public class CustomTrackableEventHandler : DefaultObserverEventHandler
{
    // 在Inspector面板中拖入你的UI文本组件，用来显示识别结果
    public Text statusText;

    // 此方法在目标被“找到”时由Vuforia引擎自动调用
    
    protected override void OnTrackingFound()
    {
        base.OnTrackingFound();
        string trackableName = gameObject.name;  // 直接取挂载脚本的物体名
        Debug.Log($"✅ 识别到目标: {trackableName}");
        if (statusText != null)
            statusText.text = $"识别到目标: {trackableName}";
    }

    // 此方法在目标“丢失”时自动调用，用于重置UI状态
    protected override void OnTrackingLost()
    {
        base.OnTrackingLost();

        // 在控制台打印丢失信息
        Debug.Log("❌ 目标已丢失");

        // 清空UI上的提示
        if (statusText != null)
        {
            statusText.text = "未识别到目标";
        }
    }
}