using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Vuforia;

public class GridOrderManager : MonoBehaviour
{
    [Header("UI显示")]
    public Text displayText;                // 显示2x4矩阵结果
    public Text debugCountText;            // 可选，显示已识别数量

    [Header("网格参数")]
    public int rows = 2;                   // 行数
    public int cols = 4;                   // 列数

    // 存储当前所有被识别到的块：Key为块的名字，Value为它的Transform
    private Dictionary<string, Transform> trackedBlocks = new Dictionary<string, Transform>();
    private bool isDirty = false;          // 标记是否需要刷新显示

    /// <summary>
    /// 由各个ImageTarget在识别到时调用
    /// </summary>
    public void RegisterBlock(string blockName, Transform blockTransform)
    {
        if (!trackedBlocks.ContainsKey(blockName))
        {
            trackedBlocks.Add(blockName, blockTransform);
            isDirty = true;
            Debug.Log($"注册块: {blockName}");
        }
    }

    /// <summary>
    /// 由各个ImageTarget在丢失跟踪时调用
    /// </summary>
    public void UnregisterBlock(string blockName)
    {
        if (string.IsNullOrEmpty(blockName)) return;   // 防止空键

        if (trackedBlocks.ContainsKey(blockName))
        {
            trackedBlocks.Remove(blockName);
            isDirty = true;
            Debug.Log($"注销块: {blockName}");
        }
    }



    // 每帧检测是否需要刷新UI
    void Update()
    {
        if (isDirty)
        {
            UpdateGridDisplay();
            isDirty = false;
        }
    }

    /// <summary>
    /// 核心排序逻辑：按空间位置生成2x4矩阵
    /// </summary>
    void UpdateGridDisplay()
    {
        if (trackedBlocks.Count == 0)
        {
            displayText.text = "尚未识别到任何块";
            if (debugCountText != null) debugCountText.text = "已识别: 0 / 8";
            return;
        }

        // 1. 获取所有块的Transform列表
        var allBlocks = trackedBlocks.Values.ToList();

        // 2. 按 Z 轴排序（确定行：假设地面是XZ平面，Z轴方向为“前后”，我们先按Z分组）
        //    如果你的摄像头方向不同（比如Z轴是左右），可以调换X和Z的排序逻辑
        var sortedByZ = allBlocks.OrderBy(t => t.position.z).ToList();

        // 3. 构建显示文本
        string result = $"2x4 布局 (已识别 {trackedBlocks.Count}/8):\n";
        int index = 0;
        int totalRows = rows;

        for (int row = 0; row < totalRows; row++)
        {
            // 取出当前行对应的块（按Z排序后，每4个一组）
            var rowItems = sortedByZ.Skip(row * cols).Take(cols).ToList();

            // 在当前行内部，按 X 轴排序（从左到右）
            rowItems = rowItems.OrderBy(t => t.position.x).ToList();

            // 输出这一行的内容
            for (int col = 0; col < cols; col++)
            {
                if (col < rowItems.Count)
                {
                    // 这里显示块的名字（你可以在Unity中给每个块起好对应的类型名）
                    result += rowItems[col].name + " ";
                }
                else
                {
                    result += "[空] ";
                }
            }
            result += "\n";
        }

        // 如果识别的数量超过8个，或者显示行数不够，补齐空行（防御性编程）
        while (result.Split('\n').Length - 1 < rows)
        {
            for (int i = 0; i < cols; i++) result += "[空] ";
            result += "\n";
        }

        displayText.text = result;

        if (debugCountText != null)
            debugCountText.text = $"已识别: {trackedBlocks.Count} / 8";
    }

    // 可选：提供一个外部接口，让其他地方获取排序后的块列表
    public List<Transform> GetSortedBlocks()
    {
        var sortedByZ = trackedBlocks.Values.OrderBy(t => t.position.z).ToList();
        // 这里简单返回按Z排序再按X排序的完整列表（扁平化）
        var finalList = new List<Transform>();
        for (int row = 0; row < rows; row++)
        {
            var rowItems = sortedByZ.Skip(row * cols).Take(cols).OrderBy(t => t.position.x).ToList();
            finalList.AddRange(rowItems);
        }
        return finalList;
    }
}