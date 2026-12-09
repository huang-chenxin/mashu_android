using UnityEngine;
using Vuforia;

public class CustomObserverEventHandler : DefaultObserverEventHandler
{
    [Header("自定义扩展")]
    public GridOrderManager gridManager;

    private string blockID;

    protected override void Start()
    {
        // ✅ 先初始化 blockID，再调用基类 Start
        blockID = gameObject.name;
        if (string.IsNullOrEmpty(blockID))
            blockID = "UnknownBlock";

        if (gridManager == null)
            gridManager = FindObjectOfType<GridOrderManager>();

        base.Start();   // 此时 blockID 已就绪
    }

    protected override void OnTrackingFound()
    {
        base.OnTrackingFound();
        if (gridManager != null)
        {
            gridManager.RegisterBlock(blockID, transform);
        }
        else
        {
            Debug.LogError("GridOrderManager 未找到，请检查场景");
        }
    }

    protected override void OnTrackingLost()
    {
        base.OnTrackingLost();
        if (gridManager != null && !string.IsNullOrEmpty(blockID))
        {
            gridManager.UnregisterBlock(blockID);
        }
        else
        {
            Debug.LogWarning("blockID 为空或 GridManager 为空，无法注销");
        }
    }
}